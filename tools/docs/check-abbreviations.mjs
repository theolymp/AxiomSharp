// Checks that every abbreviation used at least three times in the prose of the documentation has an entry in
// docs/template/public/abbreviations.json, so that hovering over it shows what it stands for.
// Usage: node tools/docs/check-abbreviations.mjs
import { readFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';

const list = JSON.parse(readFileSync('docs/template/public/abbreviations.json', 'utf8'));
// Names, words, units and symbols in capitals that do not stand for something longer or need no explanation.
const ignored = new Set(`NET NOTE TIP WARNING IMPORTANT AND OR NOT NAND NOR SWAP CHANGELOG README LICENSE COMMERCIAL
  AMD WSL2 KB MB GB II III IV MW MJ MV GW GV NP NN DD DN ND SL SO GL TX FX FV HS GH AB PA CZ`.split(/\s+/));

const files = execFileSync('git', ['ls-files', 'docs/*.md'], { encoding: 'utf8' }).split('\n')
  .filter(f => f && !f.startsWith('docs/internal/'));
const count = new Map();
for (const file of files) {
  const prose = readFileSync(file, 'utf8')
    .replace(/^(`{3,}|~{3,})[^]*?^\1/gm, ' ').replace(/`[^`\n]*`/g, ' ')
    .replace(/\$\$[^]*?\$\$/g, ' ').replace(/\$[^$\n]*\$/g, ' ')
    .replace(/\]\([^)]*\)/g, '] ').replace(/<[^>]*>/g, ' ');
  for (const [word] of prose.matchAll(/(?<![\w\\])[A-Z][A-Z0-9]*[A-Z][A-Z0-9]*(?=s?(?!\w))/g)) {
    if (!Object.hasOwn(list, word) && !ignored.has(word) && !/^AXS\d+$/.test(word)) count.set(word, (count.get(word) ?? 0) + 1);
  }
}
const missing = [...count].filter(([, n]) => n >= 3).sort((a, b) => b[1] - a[1]);
for (const [word, n] of missing) console.log(`${word}: used ${n} times, no entry in abbreviations.json`);
console.log(`${Object.keys(list).length} abbreviations, ${missing.length} missing`);
process.exit(missing.length ? 1 : 0);
