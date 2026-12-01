using System;
using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Threading;
using Sorolla.Palette.Adapters;
using UnityEngine;

namespace Sorolla.Palette
{
    internal sealed class QaBridgeServer : MonoBehaviour
    {
        internal const int Port = 8765;
        const string LoopbackPrefix = "http://127.0.0.1:8765/";
        const string LocalhostPrefix = "http://localhost:8765/";
        const int MaxRequestsPerFrame = 4;
        const int MaxPendingRequests = 16;
        const int MaxRequestBodyBytes = 4096;

        static QaBridgeServer s_instance;

        readonly ConcurrentQueue<PendingRequest> _pending = new ConcurrentQueue<PendingRequest>();
        int _pendingCount;
        HttpListener _listener;
        volatile bool _running;

        internal static bool IsArmed => s_instance != null && s_instance._running;

        internal static void Ensure(GameObject host)
        {
            if (s_instance != null) return;

            s_instance = host.GetComponent<QaBridgeServer>();
            if (s_instance == null)
                s_instance = host.AddComponent<QaBridgeServer>();
        }

        internal static void Arm()
        {
            if (s_instance == null) return;
            s_instance.StartServer();
        }

        internal static void Disarm()
        {
            if (s_instance == null) return;
            s_instance.StopServer();
        }

        void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(this);
                return;
            }

            s_instance = this;

            SorollaDiagnostics.EnsureLogBridge();
            SorollaDiagnostics.InstallUnityLogSink();

            StartServer();
        }

        void StartServer()
        {
            if (_running) return;

            if (!HttpListener.IsSupported)
            {
                PaletteLog.Vital("[Palette:QaBridge] HttpListener unsupported on this platform; bridge disabled.");
                return;
            }

            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add(LoopbackPrefix);
                _listener.Prefixes.Add(LocalhostPrefix);
                _listener.Start();
                _running = true;
                _listener.BeginGetContext(OnContext, null);
                PaletteLog.Vital($"[Palette:QaBridge] Listening on {LoopbackPrefix} (and localhost)");
            }
            catch (Exception e)
            {
                _running = false;
                SafeCloseListener();
                PaletteLog.Vital($"[Palette:QaBridge] Could not bind {LoopbackPrefix}: {e.Message}");
            }
        }

        void StopServer()
        {
            if (!_running && _listener == null) return;

            _running = false;
            SafeCloseListener();

            while (_pending.TryDequeue(out PendingRequest request))
            {
                Interlocked.Decrement(ref _pendingCount);
                TryAbort(request.Context);
            }

            PaletteLog.Vital("[Palette:QaBridge] Stopped.");
        }

        void SafeCloseListener()
        {
            if (_listener == null) return;
            try { _listener.Close(); }
            catch { }
            _listener = null;
        }

        void OnContext(IAsyncResult ar)
        {
            HttpListener listener = _listener;
            if (listener == null || !_running) return;

            HttpListenerContext ctx;
            try
            {
                ctx = listener.EndGetContext(ar);
            }
            catch
            {
                return;
            }

            try
            {
                if (_running)
                    listener.BeginGetContext(OnContext, null);
            }
            catch
            {
            }

            if (!_running)
            {
                TryAbort(ctx);
                return;
            }

            if (Interlocked.Increment(ref _pendingCount) > MaxPendingRequests)
            {
                Interlocked.Decrement(ref _pendingCount);
                WriteJson(ctx, 503, "{\"ok\":false,\"detail\":\"bridge_busy\"}");
                return;
            }

            PendingRequest request = PrepareRequest(ctx);
            if (request == null)
            {
                Interlocked.Decrement(ref _pendingCount);
                return;
            }
            if (!_running)
            {
                Interlocked.Decrement(ref _pendingCount);
                TryAbort(ctx);
                return;
            }
            _pending.Enqueue(request);
        }

        void Update()
        {
            if (!_running) return;

            SorollaDiagnostics.UpdatePolling();

            for (int i = 0; i < MaxRequestsPerFrame && _pending.TryDequeue(out PendingRequest request); i++)
            {
                Interlocked.Decrement(ref _pendingCount);
                HandleRequest(request);
            }
        }

        void HandleRequest(PendingRequest request)
        {
            HttpListenerContext ctx = request.Context;
            try
            {
                string path = request.Path;
                string method = request.Method;

                if (!IsQaPath(path))
                {
                    WriteJson(ctx, 404, "{\"ok\":false,\"detail\":\"unknown_endpoint\"}");
                    return;
                }

                if (path == "/qa/snapshot" && method == "GET")
                {
                    WriteJson(ctx, 200, QaSnapshot.Build());
                    return;
                }

                if (path == "/qa/exec" && method == "POST")
                {
                    HandleExec(ctx, request.Body);
                    return;
                }

                WriteJson(ctx, 404, "{\"ok\":false,\"detail\":\"unknown_endpoint\"}");
            }
            catch (Exception e)
            {
                PaletteLog.Verbose($"[Palette:QaBridge] Request handling failed: {e.Message}");
                TryAbort(ctx);
            }
        }

        static bool IsQaPath(string path) =>
            path == "/qa" || path.StartsWith("/qa/", StringComparison.Ordinal);

        void HandleExec(HttpListenerContext ctx, string body)
        {
            string action;
            try
            {
                action = string.IsNullOrEmpty(body) ? null : JsonUtility.FromJson<ExecRequest>(body)?.action;
            }
            catch (Exception e)
            {
                PaletteLog.Verbose($"[Palette:QaBridge] exec body parse failed: {e.Message}");
                WriteJson(ctx, 400, "{\"ok\":false,\"detail\":\"bad_request\"}");
                return;
            }

            bool ok = QaActionRegistry.TryInvoke(action, null, out string detail);
            PaletteLog.Vital($"[Palette:QaBridge] exec '{action ?? "(none)"}' -> {(ok ? "accepted" : $"refused ({detail})")}.");

            if (ok)
            {
                WriteJson(ctx, 200, "{\"ok\":true}");
                return;
            }

            WriteJson(ctx, 400, BuildError(detail));
        }

        static PendingRequest PrepareRequest(HttpListenerContext ctx)
        {
            HttpListenerRequest request = ctx.Request;
            string path = request.Url?.AbsolutePath ?? "";
            string method = request.HttpMethod;

            if (!IsQaPath(path))
            {
                WriteJson(ctx, 404, "{\"ok\":false,\"detail\":\"unknown_endpoint\"}");
                return null;
            }

            if (path != "/qa/exec" || method != "POST")
                return new PendingRequest(ctx, path, method, null);

            if (TryRejectBody(ctx))
                return null;

            if (!request.HasEntityBody || request.ContentLength64 == 0)
                return new PendingRequest(ctx, path, method, string.Empty);

            try
            {
                byte[] buffer = new byte[(int)request.ContentLength64];
                int read = 0;
                while (read < buffer.Length)
                {
                    int count = request.InputStream.Read(buffer, read, buffer.Length - read);
                    if (count == 0)
                        break;
                    read += count;
                }
                if (read != buffer.Length)
                {
                    WriteJson(ctx, 400, "{\"ok\":false,\"detail\":\"incomplete_request_body\"}");
                    return null;
                }
                return new PendingRequest(ctx, path, method,
                    (request.ContentEncoding ?? Encoding.UTF8).GetString(buffer));
            }
            catch
            {
                WriteJson(ctx, 400, "{\"ok\":false,\"detail\":\"bad_request\"}");
                return null;
            }
        }

        static bool TryRejectBody(HttpListenerContext ctx)
        {
            HttpListenerRequest request = ctx.Request;
            if (request == null || !request.HasEntityBody) return false;

            if (request.ContentLength64 < 0)
            {
                WriteJson(ctx, 411, "{\"ok\":false,\"detail\":\"length_required\"}");
                return true;
            }

            if (request.ContentLength64 > MaxRequestBodyBytes)
            {
                WriteJson(ctx, 413, "{\"ok\":false,\"detail\":\"request_body_too_large\"}");
                return true;
            }

            return false;
        }

        static string BuildError(string detail)
        {
            var sb = new StringBuilder(48);
            sb.Append("{\"ok\":false,\"detail\":");
            QaJson.AppendString(sb, detail);
            sb.Append('}');
            return sb.ToString();
        }

        static void WriteJson(HttpListenerContext ctx, int statusCode, string json)
        {
            try
            {
                byte[] payload = Encoding.UTF8.GetBytes(json);
                ctx.Response.StatusCode = statusCode;
                ctx.Response.ContentType = "application/json";
                ctx.Response.ContentLength64 = payload.Length;
                ctx.Response.OutputStream.Write(payload, 0, payload.Length);
                ctx.Response.OutputStream.Close();
            }
            catch
            {
                TryAbort(ctx);
            }
        }

        static void TryAbort(HttpListenerContext ctx)
        {
            try { ctx.Response.Abort(); }
            catch { }
        }

        [Serializable]
        sealed class ExecRequest
        {
            public string action;
        }

        sealed class PendingRequest
        {
            internal readonly HttpListenerContext Context;
            internal readonly string Path;
            internal readonly string Method;
            internal readonly string Body;

            internal PendingRequest(HttpListenerContext context, string path, string method, string body)
            {
                Context = context;
                Path = path;
                Method = method;
                Body = body;
            }
        }

        void OnApplicationQuit()
        {
            StopServer();
        }

        void OnDestroy()
        {
            if (s_instance != this) return;
            StopServer();
            s_instance = null;
        }
    }
}
