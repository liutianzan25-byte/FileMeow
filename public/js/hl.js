import hljs from '../vendor/hljs/es/common.js';

const ALIAS = {
  js: 'javascript', jsx: 'javascript', mjs: 'javascript', cjs: 'javascript',
  ts: 'typescript', tsx: 'typescript',
  py: 'python', python3: 'python',
  sh: 'bash', shell: 'bash', zsh: 'bash', console: 'bash',
  yml: 'yaml', md: 'markdown', markdown: 'markdown',
  html: 'xml', vue: 'xml', svg: 'xml', htm: 'xml',
  rs: 'rust', golang: 'go', kt: 'kotlin',
  'c++': 'cpp', csharp: 'csharp', 'c#': 'csharp',
  objc: 'objectivec', 'objective-c': 'objectivec',
  dockerfile: 'dockerfile', make: 'makefile',
  jsonc: 'json', json5: 'json',
  text: 'plaintext', txt: 'plaintext', plain: 'plaintext',
  psql: 'pgsql', postgresql: 'pgsql',
};

const pending = new Map();

export async function ensureLang(lang) {
  if (!lang) return null;
  const key = ALIAS[lang.toLowerCase()] || lang.toLowerCase();
  if (hljs.getLanguage(key)) return key;
  if (pending.has(key)) return pending.get(key);
  const p = (async () => {
    try {
      const mod = await import(`../vendor/hljs/es/languages/${key}.js`);
      hljs.registerLanguage(key, mod.default);
      return key;
    } catch {
      return null;
    } finally {
      pending.delete(key);
    }
  })();
  pending.set(key, p);
  return p;
}

export function highlightSync(code, lang) {
  const key = lang ? (ALIAS[lang.toLowerCase()] || lang.toLowerCase()) : null;
  try {
    if (key && hljs.getLanguage(key)) return hljs.highlight(code, { language: key, ignoreIllegals: true }).value;
    return hljs.highlightAuto(code, hljs.listLanguages().slice(0, 12)).value;
  } catch {
    return null;
  }
}

export async function highlight(code, lang) {
  const key = await ensureLang(lang);
  try {
    if (key) return hljs.highlight(code, { language: key, ignoreIllegals: true }).value;
    return hljs.highlightAuto(code).value;
  } catch {
    return null;
  }
}

export function escapeHtml(s) {
  return String(s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

export default hljs;