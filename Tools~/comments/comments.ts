import { execFileSync } from "node:child_process"
import { createHash } from "node:crypto"
import { existsSync, lstatSync, mkdirSync, readFileSync, writeFileSync } from "node:fs"
import { join, relative } from "node:path"
import { parseSync } from "oxc-parser"

type Config = { skip?: string[]; published?: string[]; adr?: string; adrDepth?: number; lang?: Record<string, string>; data?: string[]; allowed?: Record<string, number> }
type Node = { type: string; start: number; end: number; [key: string]: unknown }
type Found = { start: number; end: number; symbol: string; drop?: [number, number]; replace?: string; inString?: boolean }
type Comment = Found & { id: string; block: string; hash: string; file: string; line: number; last: number; own: boolean; text: string }

const ROOT = execFileSync("git", ["rev-parse", "--show-toplevel"], { cwd: import.meta.dirname, encoding: "utf8" }).trim()
const CONFIG = join(import.meta.dirname, "comments.json")
const config: Config = existsSync(CONFIG) ? JSON.parse(readFileSync(CONFIG, "utf8")) : {}
const SKIP = config.skip ?? []
const PUBLISHED = config.published ?? []
const ADR = config.adr ?? "docs/adr/comments.md"
const DATA = new Set(["md", "txt", "jsonl", "tsv", "csv", "lock", "png", "jpg", "jpeg", "webp", "gif", "ico", "glb", "mp3", "mp4", "wav", "woff2", "otf", "ttf", ...(config.data ?? [])])
const LANG: Record<string, string> = { ts: "ts", mts: "ts", cts: "ts", tsx: "tsx", js: "js", mjs: "js", cjs: "js", jsx: "jsx", json: "jsonc", jsonc: "jsonc", html: "markup", svg: "markup", xml: "markup", css: "css", sql: "sql", sol: "c", cs: "c", java: "c", swift: "swift", sh: "sh", py: "py", ".gitignore": "hash", ".env": "hash", _headers: "hash", ...config.lang }
const JS = new Set(["ts", "tsx", "js", "jsx"])
const DIRECTIVE = /^(?:\/\/+|\/\*+|#|--|<!--)\s*(?:@ts-|eslint-|eslint (?:disable|enable)|prettier-ignore|biome-ignore|oxlint|@vite-ignore|[#@]__PURE__|webpack\w+:|<reference |@jsx|[#@] sourceMappingURL|c8 ignore|istanbul ignore|v8 ignore|SPDX-License-Identifier|solhint-|forge-config:|ReSharper |noinspection|swiftlint:|shellcheck |type: ?ignore|noqa|pylint:|pragma:|-\*- coding|@license|copyright)/i
const EMBEDDED = /(^[ \t]*|[;{}),][ \t]*)(\/\/(?:(?!\\n)[^\n])*|\/\*[\s\S]*?\*\/)/gm

const read = (file: string) => readFileSync(join(ROOT, file), "utf8")
const isOwn = (t: string, start: number) => !t.slice(t.lastIndexOf("\n", start - 1) + 1, start).trim()
const squash = (t: string) => t.replace(/\s+/g, "")

function key(file: string) {
  const base = file.slice(file.lastIndexOf("/") + 1)
  if (base.startsWith(".env")) return ".env"
  const dot = base.lastIndexOf(".")
  if (dot > 0) return base.slice(dot + 1)
  const first = read(file).split("\n", 1)[0]
  return first.startsWith("#!") ? (first.includes("node") ? "js" : first.includes("python") ? "py" : "sh") : base
}

const git = (...args: string[]) => execFileSync("git", args, { cwd: ROOT, encoding: "utf8", maxBuffer: 1 << 28 }).split("\0").filter(Boolean)
const owned = (f: string) => !SKIP.some((s) => f.startsWith(s)) && existsSync(join(ROOT, f)) && lstatSync(join(ROOT, f)).isFile()
const tracked = () => git("ls-files", "-z").filter(owned)
const scanned = () => [...tracked(), ...git("ls-files", "-z", "--others", "--exclude-standard").filter(owned)].filter((f) => LANG[key(f)])

const BY_ID = new Set(["FunctionDeclaration", "FunctionExpression", "ClassDeclaration", "ClassExpression", "TSInterfaceDeclaration", "TSTypeAliasDeclaration", "TSEnumDeclaration", "TSModuleDeclaration", "TSEnumMember", "VariableDeclarator"])
const BY_KEY = new Set(["MethodDefinition", "TSMethodSignature", "PropertyDefinition", "TSPropertySignature", "Property"])
const nameOf = (n: Node) => {
  if (n.type === "ExportDefaultDeclaration") return "default"
  const id = (BY_ID.has(n.type) ? n.id : BY_KEY.has(n.type) && !n.computed ? n.key : undefined) as Node | null | undefined
  if (!id) return
  if (id.type === "Identifier" || id.type === "PrivateIdentifier") return id.name as string
  return id.type === "Literal" && (typeof id.value === "string" || typeof id.value === "number") ? String(id.value) : undefined
}
function walk(n: unknown, visit: (n: Node) => void) {
  if (Array.isArray(n)) for (const x of n) walk(x, visit)
  if (!n || typeof n !== "object" || Array.isArray(n)) return
  if (typeof (n as Node).type === "string") visit(n as Node)
  for (const k in n) walk((n as Node)[k], visit)
}
function parse(file: string, t: string, lang: string) {
  const r = parseSync("f." + lang, t, { lang: lang as "ts" | "tsx" | "js" | "jsx", sourceType: "unambiguous" })
  if (r.errors.length && !r.program.body.length) throw new Error(file + " does not parse: " + r.errors[0].message)
  return r
}
const isEmptyJsx = (n: Node) => n.type === "JSXExpressionContainer" && (n.expression as Node).type === "JSXEmptyExpression"
const LEAD = /^(?:\s|export|default|declare|const|let|var|async|function|class|interface|type|enum|abstract|public|private|protected|static|readonly|override|namespace|get|set|\*|@[\w.]+(?:\([^)]*\))?)*$/
const lineEnd = (t: string, p: number) => (t.indexOf("\n", p) < 0 ? t.length : t.indexOf("\n", p))


function jsScan(file: string, t: string, lang: string): Found[] {
  const r = parse(file, t, lang)
  const named: { start: number; end: number; name: string }[] = []
  const empty: Node[] = []
  const found: Found[] = []
  walk(r.program, (n) => {
    const name = nameOf(n)
    if (name) named.push({ start: n.start, end: n.end, name })
    if (isEmptyJsx(n)) empty.push(n)
    if (n.type !== "TemplateElement") return
    const raw = String((n.value as { raw: string }).raw)
    const from = t.indexOf(raw, n.start)
    if (from < 0 || from + raw.length > n.end) return
    for (const m of raw.matchAll(EMBEDDED)) {
      const start = from + m.index + m[1].length
      found.push({ start, end: start + m[2].length, symbol: "", inString: true })
    }
  })
  for (const c of r.comments) {
    if (c.start === 0 && t.startsWith("#!")) continue
    const box = empty.find((e) => e.start <= c.start && e.end >= c.end)
    found.push({ start: c.start, end: c.end, symbol: "", drop: box && [box.start, box.end] })
  }
  return found
    .sort((a, b) => a.start - b.start)
    .map((c) => {
      const chain = named.filter((n) => n.start <= c.start && n.end >= c.end).map((n) => n.name)
      if (!isOwn(t, c.start)) {
        const ls = t.lastIndexOf("\n", c.start - 1) + 1
        const prev = named.filter((n) => n.end <= c.start && n.end >= ls && n.start >= ls).sort((a, b) => b.end - a.end || a.start - b.start)[0]
        return { ...c, symbol: [...chain, ...(prev ? [prev.name] : [])].join(".") }
      }
      const next = named.filter((n) => n.start >= c.end).sort((a, b) => a.start - b.start)[0]
      const lead = next && LEAD.test(t.slice(c.end, next.start).replace(/\/\/[^\n]*|\/\*[\s\S]*?\*\//g, ""))
      return { ...c, symbol: [...chain, ...(lead ? [next.name] : [])].join(".") }
    })
}
const inline = (body: string) => {
  try {
    return jsScan("an inline script", body, "js")
  } catch {
    return []
  }
}

function cssScan(t: string): Found[] {
  const out: Found[] = []
  const stack: string[] = []
  let head = 0
  for (let i = 0; i < t.length; ) {
    const ch = t[i]
    if (ch === '"' || ch === "'") {
      let j = i + 1
      while (j < t.length && t[j] !== ch) j += t[j] === "\\" ? 2 : 1
      i = j + 1
      continue
    }
    if (t.startsWith("/*", i)) {
      const end = t.indexOf("*/", i + 2) < 0 ? t.length : t.indexOf("*/", i + 2) + 2
      const rule = isOwn(t, i) ? /^\s*([^{};]+)\{/.exec(t.slice(end).replace(/\/\*[\s\S]*?\*\//g, ""))?.[1].trim() : undefined
      out.push({ start: i, end, symbol: [...stack, ...(rule ? [rule] : [])].filter(Boolean).join(" > ") })
      i = end
      continue
    }
    if (ch === "{") stack.push(t.slice(head, i).replace(/\/\*[\s\S]*?\*\//g, "").trim())
    else if (ch === "}") stack.pop()
    if (ch === "{" || ch === "}" || ch === ";") head = i + 1
    i++
  }
  return out
}

function markupScan(t: string, bodies: string[] = []): Found[] {
  const out: Found[] = []
  for (let i = 0; i < t.length; ) {
    if (t.startsWith("<!--", i)) {
      const end = t.indexOf("-->", i + 4) < 0 ? t.length : t.indexOf("-->", i + 4) + 3
      const tag = /<([a-zA-Z][\w-]*)([^>]*)>/.exec(t.slice(end))
      const at = tag && (/\bid="([^"]+)"/.exec(tag[2])?.[1] ? "#" + /\bid="([^"]+)"/.exec(tag[2])![1] : /\bclass="([^"\s]+)/.exec(tag[2]) ? "." + /\bclass="([^"\s]+)/.exec(tag[2])![1] : "")
      out.push({ start: i, end, symbol: tag ? tag[1] + at : "" })
      i = end
      continue
    }
    if (t[i] === "<" && /[a-zA-Z!?/]/.test(t[i + 1] ?? "")) {
      let j = i + 1
      let q = ""
      for (; j < t.length && (q || t[j] !== ">"); j++) if (q ? t[j] === q : t[j] === '"' || t[j] === "'") q = q ? "" : t[j]
      const tag = /^<(script|style)\b/i.exec(t.slice(i, j))?.[1].toLowerCase()
      i = j + 1
      if (tag && t[j - 1] !== "/") {
        const close = t.toLowerCase().indexOf("</" + tag, i)
        const end = close < 0 ? t.length : close
        const body = t.slice(i, end)
        if (tag === "script") bodies.push(body)
        for (const c of tag === "style" ? cssScan(body) : inline(body)) out.push({ ...c, start: c.start + i, end: c.end + i, drop: c.drop && [c.drop[0] + i, c.drop[1] + i] })
        i = end
      }
      continue
    }
    i++
  }
  return out
}

type Lex = { line: string; block?: boolean; nest?: boolean; quotes: string; escape: string; triple?: boolean; wordStart?: boolean; lineStart?: boolean }
const LEX: Record<string, Lex> = {
  c: { line: "//", block: true, quotes: "\"'", escape: "\"'", triple: true },
  swift: { line: "//", block: true, nest: true, quotes: '"', escape: '"', triple: true },
  sql: { line: "--", block: true, quotes: "'\"", escape: "" },
  sh: { line: "#", quotes: "'\"`", escape: '"`', wordStart: true },
  hash: { line: "#", quotes: "", escape: "", lineStart: true },
}
const DECL = /\b(?:contract|library|interface|struct|enum|class|record|function|func|modifier|event|error|protocol|extension|TABLE|INDEX|VIEW|TRIGGER)\s+(?:IF\s+NOT\s+EXISTS\s+)?(\w+)/i
const CALL = /(\w+)\s*\([^()]*\)[^()]*$/
const NOT_A_NAME = new Set(["if", "for", "foreach", "while", "switch", "catch", "using", "lock", "return", "new", "else", "do", "try", "unchecked", "assembly", "emit", "require"])
const nameIn = (head: string) => {
  const decl = DECL.exec(head)?.[1]
  if (decl) return decl
  const call = CALL.exec(head)?.[1]
  if (call && !NOT_A_NAME.has(call)) return call
  return /(\w+)["']?\s*(?:=|:)(?!:)/.exec(head)?.[1]
}

function lex(t: string, lang: string): Found[] {
  const o = LEX[lang]
  const out: Found[] = []
  const heredocs: string[] = []
  for (let i = 0; i < t.length; ) {
    const ch = t[i]
    if (lang === "sh" && ch === "<" && t.startsWith("<<", i)) {
      const opened = t.startsWith("<<<", i) ? null : /^<<-?[ \t]*(['"]?)([\w.-]+)\1/.exec(t.slice(i, i + 200))
      if (opened) heredocs.push(opened[2])
      i += opened ? opened[0].length : 3
      continue
    }
    if (ch === "\n" && heredocs.length) {
      const word = heredocs.shift()
      let j = i + 1
      while (j < t.length && t.slice(j, lineEnd(t, j)).trim() !== word) j = lineEnd(t, j) + 1
      i = j < t.length ? lineEnd(t, j) : i + 1
      continue
    }
    const starts = o.lineStart ? isOwn(t, i) : !o.wordStart || i === 0 || /[\s;&|()]/.test(t[i - 1])
    if (t.startsWith(o.line, i) && starts && !(i === 0 && t.startsWith("#!"))) {
      out.push({ start: i, end: lineEnd(t, i), symbol: "" })
      i = lineEnd(t, i)
      continue
    }
    if (o.block && t.startsWith("/*", i)) {
      let depth = 1
      let j = i + 2
      while (j < t.length && depth) {
        if (o.nest && t.startsWith("/*", j)) (depth++, (j += 2))
        else if (t.startsWith("*/", j)) (depth--, (j += 2))
        else j++
      }
      out.push({ start: i, end: j, symbol: "" })
      i = j
      continue
    }
    if (o.quotes.includes(ch)) {
      const close = o.triple && t.startsWith(ch.repeat(3), i) ? ch.repeat(3) : ch
      let j = i + close.length
      while (j < t.length && !t.startsWith(close, j)) j += o.escape.includes(ch) && t[j] === "\\" ? 2 : 1
      i = j + close.length
      continue
    }
    i++
  }
  let code = t
  for (const c of out) code = code.slice(0, c.start) + " ".repeat(c.end - c.start) + code.slice(c.end)
  return out.map((c) => {
    if (lang === "hash") return { ...c, symbol: /^\s*([^\s=#]+)/m.exec(code.slice(c.end).replace(/^\s*\n/, ""))?.[1] ?? "" }
    if (lang === "sh") return c
    if (lang === "sql") {
      const from = code.lastIndexOf(";", c.start) + 1
      const to = code.indexOf(";", c.end)
      return { ...c, symbol: DECL.exec(code.slice(from, to < 0 ? code.length : to))?.[1] ?? "" }
    }
    const stack: (string | undefined)[] = []
    let head = 0
    for (let i = 0; i < c.start; i++) {
      if (code[i] === "{") stack.push(nameIn(code.slice(head, i)))
      else if (code[i] === "}") stack.pop()
      if ("{};".includes(code[i])) head = i + 1
    }
    const ls = t.lastIndexOf("\n", c.start - 1) + 1
    const rest = code.slice(c.end).trimStart()
    const own = isOwn(t, c.start) ? nameIn(rest.slice(0, rest.search(/[{;\n]|$/))) : nameIn(code.slice(ls, c.start))
    return { ...c, symbol: [...stack, own].filter(Boolean).join(".") }
  })
}

const PY = String.raw`
import ast, io, json, sys, tokenize
src = sys.stdin.read()
lines = src.splitlines(keepends=True)
starts = [0]
for l in lines: starts.append(starts[-1] + len(l))
at = lambda r, c: starts[r - 1] + c
chars = lambda r, b: len(lines[r - 1].encode()[:b].decode())
tree = ast.parse(src)
defs = sorted((n.lineno, n.end_lineno, n.name) for n in ast.walk(tree) if isinstance(n, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)))
def name(st):
    if hasattr(st, "name"): return st.name
    if isinstance(st, ast.Assign) and isinstance(st.targets[0], ast.Name): return st.targets[0].id
def symbol(first, last):
    chain = [n for (a, b, n) in defs if a <= first <= b]
    after = [st for st in tree.body if st.lineno > last]
    nxt = name(after[0]) if after and not chain else None
    return ".".join(chain + ([nxt] if nxt else []))
out = []
for tok in tokenize.generate_tokens(io.StringIO(src).readline):
    if tok.type == tokenize.COMMENT and not (tok.start[0] == 1 and tok.string.startswith("#!")):
        out.append([at(*tok.start), at(*tok.end), None, symbol(tok.start[0], tok.end[0])])
for node in ast.walk(tree):
    if isinstance(node, (ast.Module, ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)) and node.body:
        d = node.body[0]
        if isinstance(d, ast.Expr) and isinstance(d.value, ast.Constant) and isinstance(d.value.value, str):
            s, e = at(d.lineno, chars(d.lineno, d.col_offset)), at(d.end_lineno, chars(d.end_lineno, d.end_col_offset))
            out.append([s, e, "pass" if len(node.body) == 1 and not isinstance(node, ast.Module) else None, symbol(d.lineno, d.end_lineno)])
print(json.dumps(out))
`
const pyScan = (t: string): Found[] =>
  (JSON.parse(execFileSync("python3", ["-I", "-c", PY], { input: t, encoding: "utf8" })) as [number, number, string | null, string][]).map(([start, end, replace, symbol]) => ({ start, end, symbol, replace: replace ?? undefined })).sort((a, b) => a.start - b.start)

function found(file: string, t: string, bodies?: string[]): Found[] {
  const lang = LANG[key(file)]
  if (PUBLISHED.includes(file)) return []
  const all = JS.has(lang) ? jsScan(file, t, lang) : lang === "markup" ? markupScan(t, bodies) : lang === "css" ? cssScan(t) : lang === "py" ? pyScan(t) : lex(t, lang === "jsonc" ? "c" : lang)
  return all.filter((c) => !DIRECTIVE.test(t.slice(c.start, c.end)))
}

function clean(raw: string) {
  let s = raw
  if (s.startsWith("<!--")) s = s.slice(4, s.endsWith("-->") ? -3 : undefined)
  else if (s.startsWith("/*")) {
    s = s.slice(2, s.endsWith("*/") ? -2 : undefined).replace(/^\*+/, "")
    const ls = s.split("\n")
    if (ls.length > 1 && ls.slice(1).every((l) => /^\s*\*/.test(l) || !l.trim())) s = ls.map((l, i) => (i ? l.replace(/^\s*\* ?/, "") : l)).join("\n")
  } else if (/^("""|''')/.test(s)) s = s.slice(3, -3)
  else if (/^["']/.test(s)) s = s.slice(1, -1)
  else return s.replace(/^(\/\/+|#+|--)/, "").replace(/^ /, "").trimEnd()
  const ls = s.split("\n")
  const indent = Math.min(...ls.slice(1).filter((l) => l.trim()).map((l) => l.length - l.trimStart().length))
  return ls.map((l, i) => (i ? l.slice(Number.isFinite(indent) ? indent : 0) : l.trim())).join("\n").replace(/^\s*\n|\n\s*$/g, "").trimEnd()
}

function scan(file: string, t = read(file)): Omit<Comment, "id" | "block">[] {
  const nl = [0]
  for (let i = 0; i < t.length; i++) if (t[i] === "\n") nl.push(i + 1)
  const lineOf = (p: number) => {
    let lo = 0
    let hi = nl.length - 1
    while (lo < hi) {
      const mid = (lo + hi + 1) >> 1
      if (nl[mid] <= p) lo = mid
      else hi = mid - 1
    }
    return lo + 1
  }
  return found(file, t).map((c) => {
    const [s, e] = c.drop ?? [c.start, c.end]
    const text = clean(t.slice(c.start, c.end))
    return { ...c, file, text, hash: createHash("sha1").update(text).digest("hex").slice(0, 10), line: lineOf(c.start), last: lineOf(c.end - 1), own: isOwn(t, s) && !t.slice(e, lineEnd(t, e)).trim() }
  })
}

function all(files = scanned()): Comment[] {
  const out: Comment[] = []
  for (const file of files.sort()) {
    let prev: Comment | undefined
    for (const c of scan(file)) {
      const id = "c" + String(out.length + 1).padStart(4, "0")
      const block = prev && prev.own && c.own && c.line === prev.last + 1 ? prev.block : id
      out.push((prev = { ...c, id, block }))
    }
  }
  return out
}

function strip(t: string, cs: Found[]) {
  const edits: [number, number, string][] = []
  for (const c of cs) {
    const [s, e] = c.drop ?? [c.start, c.end]
    if (c.replace !== undefined) {
      edits.push([s, e, c.replace])
      continue
    }
    const ls = t.lastIndexOf("\n", s - 1) + 1
    const le = lineEnd(t, e)
    const before = t.slice(ls, s)
    const after = t.slice(e, le)
    const gap = before.length - before.trimEnd().length
    if (!before.trim() && !after.trim()) edits.push([ls, Math.min(le + 1, t.length), ""])
    else if (!(c.drop || t.startsWith("<!--", s)) && (!after.trim() || /^\s*[,;:)\]}]/.test(after))) edits.push([s - gap, e, ""])
    else if (c.drop || t.startsWith("<!--", s)) edits.push([s, e, ""])
    else edits.push([s, e + after.length - after.trimStart().length, /\w$/.test(before) && /^\w/.test(after) ? " " : ""])
  }
  const merge = (list: [number, number, string][]) =>
    list
      .sort((a, b) => a[0] - b[0])
      .reduce<[number, number, string][]>((m, x) => {
        const last = m.at(-1)
        if (last && x[0] <= last[1] && !x[2] && !last[2]) last[1] = Math.max(last[1], x[1])
        else m.push([...x])
        return m
      }, [])
  const lineAt = (p: number) => t.slice(p, lineEnd(t, p))
  const widened = merge(edits).map(([s, e, x]): [number, number, string] => {
    if (x || (s && t[s - 1] !== "\n") || (e < t.length && t[e - 1] !== "\n")) return [s, e, x]
    const prevStart = s ? t.lastIndexOf("\n", s - 2) + 1 : -1
    const prev = s ? t.slice(prevStart, s - 1) : ""
    const next = e < t.length ? lineAt(e) : undefined
    if ((!s || !prev.trim() || /[{([]$/.test(prev.trimEnd())) && next !== undefined && !next.trim()) return [s, Math.min(lineEnd(t, e) + 1, t.length), ""]
    if (s && !prev.trim() && (next === undefined || /^\s*[})\]]/.test(next))) return [prevStart, e, ""]
    return [s, e, x]
  })
  let out = t
  for (const [s, e, x] of merge(widened).reverse()) out = out.slice(0, s) + x + out.slice(e)
  return out
}

const PY_SHAPE = [
  "import ast, sys",
  "tree = ast.parse(sys.stdin.read())",
  "for n in ast.walk(tree):",
  "    b = getattr(n, 'body', None)",
  "    if isinstance(n, (ast.Module, ast.ClassDef, ast.FunctionDef, ast.AsyncFunctionDef)) and b and isinstance(b[0], ast.Expr) and isinstance(b[0].value, ast.Constant) and isinstance(b[0].value.value, str):",
  "        n.body = b[1:] or ([] if isinstance(n, ast.Module) else [ast.Pass()])",
  "print(ast.dump(tree))",
].join("\n")
function jsxChildren(list: Node[]) {
  const out: { type: string; value?: unknown }[] = []
  for (const k of list) {
    if (isEmptyJsx(k)) continue
    const last = out.at(-1)
    if (k.type !== "JSXText") out.push(k)
    else if (last?.type === "JSXText") last.value = String(last.value) + squash(String(k.value))
    else out.push({ type: "JSXText", value: squash(String(k.value)) })
  }
  return out.filter((k) => k.type !== "JSXText" || k.value)
}
const tree = (file: string, t: string, lang: string, strings: boolean) =>
  parsed(parse(file, t, lang), strings)
const parsed = (r: ReturnType<typeof parse>, strings: boolean) =>
  r.errors.map((e) => e.message).join("\n") +
  JSON.stringify(r.program, (k, v) => {
    if (k === "start" || k === "end") return undefined
    if (typeof v === "bigint") return String(v)
    if (strings && v && v.type === "TemplateElement") return { type: v.type, tail: v.tail, text: squash(String(v.value.raw).replace(EMBEDDED, "$1")) }
    return k === "children" && Array.isArray(v) ? jsxChildren(v) : v
  })
function shape(file: string, t: string, strings: boolean): string {
  const lang = LANG[key(file)]
  if (JS.has(lang)) return tree(file, t, lang, strings)
  if (lang === "py") return execFileSync("python3", ["-I", "-c", PY_SHAPE], { input: t, encoding: "utf8", maxBuffer: 1 << 28 })
  if (lang !== "markup") return ""
  const bodies: string[] = []
  markupScan(t, bodies)
  return bodies
    .map((b) => {
      try {
        return tree("an inline script", b, "js", strings)
      } catch {
        return squash(b)
      }
    })
    .join("\0")
}
function bare(t: string, cs: Found[]) {
  const cuts = new Map<number, [number, number, string]>()
  for (const c of cs) {
    const [s, e] = c.drop ?? [c.start, c.end]
    cuts.set(s, [s, e, c.replace ?? ""])
  }
  return squash([...cuts.values()].sort((a, b) => b[0] - a[0]).reduce((s, [a, b, x]) => s.slice(0, a) + x + s.slice(b), t))
}
function same(file: string, t: string, out: string, cs: Found[], strings: boolean) {
  try {
    return !found(file, out).some((c) => strings || !c.inString) && bare(t, cs) === squash(out) && shape(file, t, strings) === shape(file, out, strings)
  } catch {
    return false
  }
}
const lineCount = (t: string) => t.split("\n").length - (t.endsWith("\n") ? 1 : 0)
const sum = (m: Record<string, number>) => Object.values(m).reduce((a, b) => a + b, 0)
function group<T>(list: T[], by: (x: T) => string) {
  const m = new Map<string, T[]>()
  for (const x of list) m.set(by(x), [...(m.get(by(x)) ?? []), x])
  return m
}
function adrOf(file: string) {
  const p = file.split("/").slice(0, -1)
  for (let d = p.length; d > 0; d--) if (existsSync(join(ROOT, "docs/adr", p.slice(0, d).join("-") + ".md"))) return p.slice(0, d).join("/")
  return p.slice(0, config.adrDepth ?? 1).join("/")
}
const counts = (cs = all()) => cs.reduce<Record<string, number>>((m, c) => ((m[c.file] = (m[c.file] ?? 0) + 1), m), {})
const unknown = () => [...new Set(tracked().map(key))].filter((k) => !LANG[k] && !DATA.has(k))
const under = (paths: string[]) => (paths.length ? scanned().filter((f) => paths.some((p) => f === p || f.startsWith(p.replace(/\/?$/, "/")))) : scanned())

const modes: Record<string, (...args: string[]) => number | void> = {
  types() {
    const rows = new Map<string, number>()
    for (const f of tracked()) rows.set(key(f), (rows.get(key(f)) ?? 0) + 1)
    for (const [k, n] of [...rows].sort((a, b) => b[1] - a[1])) console.log(k.padEnd(18), String(n).padStart(5), LANG[k] ? "scanned as " + LANG[k] : DATA.has(k) ? "not code" : "UNKNOWN: name its scanner under lang, or list it under data, in comments.json")
    console.log("skipped:", [...SKIP, ...PUBLISHED.map((p) => p + " (published, its comments kept)")].join(", ") || "nothing")
    return unknown().length ? 1 : 0
  },
  list(...paths) {
    for (const { id, block, hash, file, symbol, line, text, inString } of all(under(paths))) console.log(JSON.stringify({ id, block, hash, file, symbol, line, text, inString }))
  },
  lines() {
    let code = 0
    let shed = 0
    let shortened = 0
    let n = 0
    let blocks = 0
    for (const f of scanned()) {
      const t = read(f)
      const cs = all([f])
      if (LANG[key(f)] !== "jsonc") code += lineCount(t)
      n += cs.length
      blocks += new Set(cs.map((c) => c.block)).size
      shortened += cs.filter((c) => !c.own).length
      shed += lineCount(t) - lineCount(strip(t, cs))
    }
    console.log(JSON.stringify({ codeLines: code, comments: n, blocks, linesShed: shed, shedOfCode: +((100 * shed) / code).toFixed(1), linesShortened: shortened }))
  },
  "strip-all"(...args) {
    const strings = args.includes("--strings")
    const paths = args.filter((a) => a !== "--strings")
    const dirty = new Set(git("status", "--porcelain", "-z", "-uall").map((l) => l.slice(3)))
    const every = all(under(paths))
    const kept = strings ? 0 : every.filter((c) => c.inString).length
    let bad = 0
    for (const [file, cs] of group(every.filter((c) => strings || !c.inString), (c) => c.file)) {
      if (dirty.has(file)) {
        console.log("skipped, it has uncommitted changes:", file)
        continue
      }
      const t = read(file)
      const out = strip(t, cs)
      if (!same(file, t, out, cs, strings)) {
        console.log("not written, the strip would change the code:", file)
        bad++
        continue
      }
      writeFileSync(join(ROOT, file), out)
    }
    if (kept) console.log(kept + " comments inside strings left: text or code? list shows them (inString); strip-all --strings <paths> takes the ones that are code")
    return bad ? 1 : 0
  },
  extract(listing, ids) {
    if (!listing || !ids) return (console.log("extract <listing> <ids file>"), 1)
    const want = new Set(readFileSync(ids, "utf8").split("\n").map((l) => l.trim().split(/\s+/)[0]).filter(Boolean))
    const rows = readFileSync(listing, "utf8").trim().split("\n").map((l) => JSON.parse(l) as Comment).filter((r) => want.has(r.id) || want.has(r.block))
    const blocks = [...group(rows, (r) => r.block).values()].map((b) => ({ file: b[0].file, symbol: b[0].symbol, text: b.map((r) => r.text).join("\n") }))
    for (const [dir, list] of group(blocks, (b) => adrOf(b.file))) {
      const path = join(ROOT, "docs/adr", (dir.replaceAll("/", "-") || "root") + ".md")
      let doc = existsSync(path) ? readFileSync(path, "utf8") : "# " + (dir || "the repo root") + "\n\nWhy the code is the way it is, kept word for word from the comments that said it.\n"
      let heading = ""
      for (const b of list) {
        if (doc.includes(b.text)) continue
        const h = "## Governs: " + b.file + (b.symbol ? " (" + b.symbol + ")" : "")
        doc += (h === heading ? "\n" : "\n" + h + "\n\n") + b.text + "\n"
        heading = h
      }
      mkdirSync(join(ROOT, "docs/adr"), { recursive: true })
      writeFileSync(path, doc)
    }
    console.log(blocks.length + " blocks extracted")
  },
  check() {
    const allowed = config.allowed ?? {}
    const cs = all()
    const now = counts(cs)
    const over = new Set(Object.keys(now).filter((f) => now[f] > (allowed[f] ?? 0)))
    for (const k of unknown()) console.log("comments: no scanner for the file type " + k + " (" + ADR + ")")
    const lines = cs.filter((c) => over.has(c.file)).map((c) => "comment in " + c.file + ":" + c.line + " (the file holds " + now[c.file] + ", allowed " + (allowed[c.file] ?? 0) + ", " + ADR + "): " + c.text.split("\n")[0])
    for (const l of lines.slice(0, 20)) console.log(l)
    if (lines.length > 20) console.log("comments: " + (lines.length - 20) + " more")
    if (!over.size) console.log("comments: " + cs.length + ", allowed " + sum(allowed))
    return over.size || unknown().length ? 1 : 0
  },
  ratchet() {
    if (modes.check()) return 1
    const { allowed: _, ...rest } = config
    const now = Object.fromEntries(Object.entries(counts()).sort())
    writeFileSync(CONFIG, JSON.stringify(Object.keys(now).length ? { ...rest, allowed: now } : rest, null, 2) + "\n")
  },
}

const [mode, ...args] = process.argv.slice(2)
if (!modes[mode]) {
  console.log("node " + relative(process.cwd(), process.argv[1]) + " " + Object.keys(modes).join(" | ") + " (list and strip-all take paths, strip-all --strings too; extract <listing> <ids file>)")
  process.exit(1)
}
process.exitCode = modes[mode](...args) ?? 0
