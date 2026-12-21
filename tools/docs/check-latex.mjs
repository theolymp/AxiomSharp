// Validates all LaTeX math in the documentation sources with KaTeX (the renderer used on the site).
//   node tools/docs/check-latex.mjs [repoRoot]
// Sources:
//   * docs/**/*.md         : $...$ and $$...$$ outside code fences / inline code / HTML comments (Typst sources)
//   * src/**/*.cs          : $...$ and $$...$$ inside /// XML doc comments (XML entities decoded)
// Exit code 1 if any formula fails to parse; prints file:line and the KaTeX error.
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';
import katex from 'katex';

const root = process.argv[2] ?? join(import.meta.dirname, '..', '..');
const skipDirs = new Set(['bin', 'obj', 'node_modules', '.git', 'api', 'template', '_site']);

function* walk(dir, ext) {
  for (const name of readdirSync(dir)) {
    const p = join(dir, name);
    if (statSync(p).isDirectory()) { if (!skipDirs.has(name)) yield* walk(p, ext); }
    else if (p.endsWith(ext)) yield p;
  }
}

const decodeXml = s => s.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&apos;/g, "'").replace(/&amp;/g, '&');

// Extract math spans from a text block; returns [{tex, display, offset}]
function extract(text) {
  const out = [];
  const re = /\$\$([\s\S]+?)\$\$|(?<![\\$\w])\$(?!\s)([^$\n]+?)(?<!\s)\$(?![\w$])/g;
  let m;
  while ((m = re.exec(text))) out.push({ tex: m[1] ?? m[2], display: m[1] !== undefined, offset: m.index });
  return out;
}

const lineOf = (text, offset) => text.slice(0, offset).split('\n').length;
let count = 0, errors = 0;

function check(file, text, lineMap) {
  for (const { tex, display, offset } of extract(text)) {
    count++;
    try {
      katex.renderToString(tex, { displayMode: display, throwOnError: true, strict: 'ignore' });
    } catch (e) {
      errors++;
      const line = lineMap ? lineMap(offset) : lineOf(text, offset);
      console.error(`${relative(root, file)}:${line}: ${e.message.replace(/^KaTeX parse error: /, '')}\n    ${tex.trim()}`);
    }
  }
}

// Markdown: blank out fenced code blocks and inline code first (keeps offsets/lines stable)
for (const file of walk(join(root, 'docs'), '.md')) {
  const raw = readFileSync(file, 'utf8');
  const text = raw
    .replace(/^(```|~~~)[\s\S]*?^\1/gm, b => b.replace(/[^\n]/g, ' '))
    .replace(/`[^`\n]*`/g, b => ' '.repeat(b.length))
    .replace(/<!--[\s\S]*?-->/g, b => b.replace(/[^\n]/g, ' '));
  check(file, text);
}

// C#: concatenate each block of consecutive /// lines, decode XML entities, keep a line map
for (const file of walk(join(root, 'src'), '.cs')) {
  const lines = readFileSync(file, 'utf8').split('\n');
  for (let i = 0; i < lines.length; i++) {
    if (!/^\s*\/\/\//.test(lines[i])) continue;
    const start = i, parts = [], starts = [];
    let len = 0;
    while (i < lines.length && /^\s*\/\/\//.test(lines[i])) {
      const content = decodeXml(lines[i].replace(/^\s*\/\/\/ ?/, '')) + '\n';
      starts.push(len); parts.push(content); len += content.length; i++;
    }
    const block = parts.join('');
    check(file, block, off => { let k = 0; while (k + 1 < starts.length && starts[k + 1] <= off) k++; return start + k + 1; });
  }
}

console.log(`check-latex: ${count} formula(s) checked, ${errors} error(s).`);
process.exit(errors ? 1 : 0);
