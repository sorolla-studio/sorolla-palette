using System;
using System.Collections.Generic;

namespace Sorolla.Palette.Adapters
{
    internal sealed class PendingActionQueue
    {
        readonly Queue<Action> _pending = new Queue<Action>();
        readonly int _cap;

        public PendingActionQueue(int cap = 0) => _cap = cap;

        public int Count => _pending.Count;

        public void Enqueue(Action action, Action onEvicted = null)
        {
            if (_cap > 0 && _pending.Count >= _cap)
            {
                onEvicted?.Invoke();
                _pending.Dequeue();
            }
            _pending.Enqueue(action);
        }

        public void Clear() => _pending.Clear();

        public void Flush(Action<Exception> onError = null)
        {
            while (_pending.Count > 0)
            {
                try { _pending.Dequeue().Invoke(); }
                catch (Exception e) { onError?.Invoke(e); }
            }
        }
    }
}
