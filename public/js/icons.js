const S = (p, extra = '') => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" ${extra}>${p}</svg>`;

export const ICONS = {
  files: S('<path d="M8 3h7l4 4v11a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z"/><path d="M15 3v4h4"/><path d="M4 7v12a3 3 0 0 0 3 3h9"/>'),
  search: S('<circle cx="11" cy="11" r="7"/><path d="m16.5 16.5 4.5 4.5"/>'),
  history: S('<path d="M3.5 12a8.5 8.5 0 1 0 2.6-6.1"/><path d="M3 4v4h4"/><path d="M12 8v4.5l3 1.8"/>'),
  star: S('<path d="m12 3.6 2.6 5.3 5.9.9-4.3 4.1 1 5.8-5.2-2.7-5.2 2.7 1-5.8L3.5 9.8l5.9-.9z"/>'),
  outline: S('<path d="M4 6h4M4 12h4M4 18h4"/><path d="M11 6h9M11 12h9M11 18h9"/>'),
  settings: S('<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.6 1.6 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.6 1.6 0 0 0-1.8-.3 1.6 1.6 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1A1.6 1.6 0 0 0 9 19.4a1.6 1.6 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.6 1.6 0 0 0 .3-1.8 1.6 1.6 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1A1.6 1.6 0 0 0 4.6 9a1.6 1.6 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.6 1.6 0 0 0 1.8.3H9a1.6 1.6 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.6 1.6 0 0 0 1 1.5 1.6 1.6 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.6 1.6 0 0 0-.3 1.8V9a1.6 1.6 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.6 1.6 0 0 0-1.5 1z"/>'),
  moon: S('<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4a8.5 8.5 0 1 0 10.5 10.5z"/>'),
  sun: S('<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/>'),
  keyboard: S('<rect x="2" y="6" width="20" height="12" rx="2"/><path d="M6 10h.01M10 10h.01M14 10h.01M18 10h.01M8 14h8"/>'),
  'folder-plus': S('<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/><path d="M12 10v5M9.5 12.5h5"/>'),
  folder: S('<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>'),
  'folder-open': S('<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v1H3z"/><path d="m3 10 h18l-2.2 8.2a1.5 1.5 0 0 1-1.45 1.1H4.6a1.5 1.5 0 0 1-1.45-1.1z"/>'),
  drive: S('<rect x="2.5" y="13" width="19" height="7" rx="2"/><path d="M5 13 7 5h10l2 8"/><path d="M6.5 16.5h.01M10 16.5h4"/>'),
  home: S('<path d="m3 10.5 9-7 9 7"/><path d="M5.5 9.5V19a1 1 0 0 0 1 1h11a1 1 0 0 0 1-1V9.5"/><path d="M10 20v-6h4v6"/>'),
  plus: S('<path d="M12 5v14M5 12h14"/>'),
  refresh: S('<path d="M20.5 12a8.5 8.5 0 1 1-2.6-6.1"/><path d="M21 4v4.5h-4.5"/>'),
  external: S('<path d="M14 4h6v6"/><path d="M20 4 11 13"/><path d="M18 14.5V19a1.5 1.5 0 0 1-1.5 1.5h-11A1.5 1.5 0 0 1 4 19V8a1.5 1.5 0 0 1 1.5-1.5H10"/>'),
  copy: S('<rect x="9" y="9" width="11.5" height="11.5" rx="2"/><path d="M5.5 15H4.8A1.3 1.3 0 0 1 3.5 13.7V4.8A1.3 1.3 0 0 1 4.8 3.5h8.9A1.3 1.3 0 0 1 15 4.8v.7"/>'),
  split: S('<rect x="3" y="4.5" width="18" height="15" rx="2"/><path d="M12 4.5v15"/>'),
  expand: S('<path d="M8 3H5a2 2 0 0 0-2 2v3M16 3h3a2 2 0 0 1 2 2v3M8 21H5a2 2 0 0 1-2-2v-3M16 21h3a2 2 0 0 0 2-2v-3"/>'),
  collapse: S('<path d="M4 8h3a1 1 0 0 0 1-1V4M20 8h-3a1 1 0 0 1-1-1V4M4 16h3a1 1 0 0 1 1 1v3M20 16h-3a1 1 0 0 0-1 1v3"/>'),
  close: S('<path d="M6 6l12 12M18 6 6 18"/>'),
  x: S('<path d="M6 6l12 12M18 6 6 18"/>'),
  'chevron-right': S('<path d="m9 5 7 7-7 7"/>'),
  'chevron-down': S('<path d="m5 9 7 7 7-7"/>'),
  'chevron-left': S('<path d="m15 5-7 7 7 7"/>'),
  'chevrons-left': S('<path d="m11 5-7 7 7 7M19 5l-7 7 7 7"/>'),
  check: S('<path d="m4.5 12.5 5 5 10-11"/>'),
  alert: S('<path d="M12 3.5 22 20H2z"/><path d="M12 9.5v4.5M12 17h.01"/>'),
  info: S('<circle cx="12" cy="12" r="9"/><path d="M12 11v5.5M12 7.8h.01"/>'),
  trash: S('<path d="M4 7h16M9.5 7V5a1 1 0 0 1 1-1h3a1 1 0 0 1 1 1v2"/><path d="M6.5 7 7.6 19.2a1.5 1.5 0 0 0 1.5 1.3h5.8a1.5 1.5 0 0 0 1.5-1.3L17.5 7"/><path d="M10.5 11v5.5M13.5 11v5.5"/>'),
  edit: S('<path d="M4 20h4L19.5 8.5a2.1 2.1 0 0 0-3-3L5 17z"/><path d="m14.5 5.5 4 4"/>'),
  save: S('<path d="M5 3h11l3 3v13a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z"/><path d="M8 3v6h7V3"/><path d="M8 21v-6h8v6"/>'),
  printer: S('<path d="M7 9V3.5h10V9"/><rect x="3" y="9" width="18" height="8" rx="2"/><path d="M7 14h10v6.5H7z"/><path d="M17.5 12h.01"/>'),
  download: S('<path d="M12 3.5v11"/><path d="m7.5 10.5 4.5 4.5 4.5-4.5"/><path d="M4 17v2.5a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1V17"/>'),
  eye: S('<path d="M2 12s3.6-6.5 10-6.5S22 12 22 12s-3.6 6.5-10 6.5S2 12 2 12z"/><circle cx="12" cy="12" r="2.6"/>'),
  code: S('<path d="m8.5 8-4.5 4 4.5 4M15.5 8l4.5 4-4.5 4"/>'),
  image: S('<rect x="3" y="4.5" width="18" height="15" rx="2"/><circle cx="8.5" cy="10" r="1.8"/><path d="m3.5 17 5-4.5 4 3.5 3.5-3 4.5 4"/>'),
  pdf: S('<path d="M6 3h8l4 4v14a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z"/><path d="M14 3v4h4"/><path d="M8.5 17v-4.5h1.4a1.4 1.4 0 0 1 0 2.8H8.5M13 17v-4.5h1.2a2.25 2.25 0 0 1 0 4.5z"/>'),
  table: S('<rect x="3" y="4.5" width="18" height="15" rx="2"/><path d="M3 9.5h18M3 14.5h18M9 4.5v15M15 4.5v15"/>'),
  json: S('<path d="M8.5 4C6 4 6.5 8 5 9.5c-1 1-2 1-2 2.5s1 1.5 2 2.5C6.5 16 6 20 8.5 20"/><path d="M15.5 4C18 4 17.5 8 19 9.5c1 1 2 1 2 2.5s-1 1.5-2 2.5C17.5 16 18 20 15.5 20"/>'),
  zip: S('<path d="M6 3h12a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z"/><path d="M11 3v2.5M13 5.5V8M11 8v2.5M13 10.5V13"/><rect x="10.5" y="13" width="3" height="4" rx="1"/>'),
  music: S('<path d="M9 18V5.5l11-2V16"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="17.5" cy="16" r="2.5"/>'),
  video: S('<rect x="2.5" y="5.5" width="14" height="13" rx="2"/><path d="m16.5 10.5 5-3v9l-5-3z"/>'),
  font: S('<path d="M5 20 12 4l7 16"/><path d="M7.8 14.5h8.4"/>'),
  binary: S('<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/><path d="M14 3h7v7M3 14h7v7"/>'),
  doc: S('<path d="M6 3h8l4 4v14a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z"/><path d="M14 3v4h4"/><path d="M8.5 12h7M8.5 15.5h7M8.5 18h4"/>'),
  ppt: S('<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M12 16v4M8.5 20h7"/><path d="M8 12V8h2.5a1.8 1.8 0 0 1 0 3.6H8"/>'),
  markdown: S('<rect x="2.5" y="5.5" width="19" height="13" rx="2.5"/><path d="M6 15.5v-7l3 3.6 3-3.6v7"/><path d="M16.5 8.5v5M14.5 11.5l2 2 2-2"/>'),
  html: S('<path d="m4 3 1.6 17L12 22l6.4-2L20 3z"/><path d="M16.5 7.5h-8l.4 4h7.2l-.5 5-3.6 1.2-3.6-1.2-.2-2.2"/>'),
  css: S('<path d="m4 3 1.6 17L12 22l6.4-2L20 3z"/><path d="M16.5 7.5h-8l.4 4h7.2l-.5 5-3.6 1.2-3.6-1.2"/>'),
  js: S('<rect x="3" y="3" width="18" height="18" rx="2.5"/><path d="M10 9v6.2a1.8 1.8 0 0 1-3.2 1.1M17.5 10.2a2.2 2.2 0 0 0-3.6 1.6c0 2.4 3.8 1.8 3.8 4a2.2 2.2 0 0 1-3.9 1.2"/>'),
  ts: S('<rect x="3" y="3" width="18" height="18" rx="2.5"/><path d="M6.5 9.5h5M9 9.5V17M17.5 10.4a2.2 2.2 0 0 0-3.6 1.6c0 2.4 3.8 1.8 3.8 4a2.2 2.2 0 0 1-3.9 1.2"/>'),
  py: S('<path d="M12 3c-3 0-4.5 1.2-4.5 3v2.5h5v1H6c-2 0-3 1.8-3 4.5S4 19 6 19h2v-2.8c0-2 1.4-3.2 3.4-3.2h3.2c1.7 0 2.9-1.2 2.9-2.9V6c0-1.8-1.5-3-3.5-3z"/><path d="M12 21c3 0 4.5-1.2 4.5-3v-2.5h-5v-1H18c2 0 3-1.8 3-4.5S20 5 18 5h-2v2.8c0 2-1.4 3.2-3.4 3.2H9.4c-1.7 0-2.9 1.2-2.9 2.9V18c0 1.8 1.5 3 3.5 3z"/><path d="M9.5 6h.01M14.5 18h.01"/>'),
  terminal: S('<rect x="2.5" y="4" width="19" height="16" rx="2"/><path d="m6.5 9.5 3 2.5-3 2.5M12.5 15h5"/>'),
  db: S('<ellipse cx="12" cy="6" rx="8" ry="3"/><path d="M4 6v12c0 1.7 3.6 3 8 3s8-1.3 8-3V6"/><path d="M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3"/>'),
  file: S('<path d="M6 3h8l4 4v14a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z"/><path d="M14 3v4h4"/>'),
  notebook: S('<path d="M5 3h13a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z"/><path d="M3 8h3M3 12h3M3 16h3"/><path d="M10 8h6M10 12h6M10 16h4"/>'),
  lock: S('<rect x="4.5" y="10.5" width="15" height="10" rx="2"/><path d="M8 10.5V7.5a4 4 0 0 1 8 0v3"/>'),
  link: S('<path d="M10 13.5a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1.2 1.2"/><path d="M14 10.5a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1.2-1.2"/>'),
  'zoom-in': S('<circle cx="11" cy="11" r="7"/><path d="m16.5 16.5 4.5 4.5M11 8.5v5M8.5 11h5"/>'),
  'zoom-out': S('<circle cx="11" cy="11" r="7"/><path d="m16.5 16.5 4.5 4.5M8.5 11h5"/>'),
  fit: S('<path d="M4 9V5.5a1.5 1.5 0 0 1 1.5-1.5H9M15 4h3.5A1.5 1.5 0 0 1 20 5.5V9M20 15v3.5a1.5 1.5 0 0 1-1.5 1.5H15M9 20H5.5A1.5 1.5 0 0 1 4 18.5V15"/>'),
  rotate: S('<path d="M20.5 12a8.5 8.5 0 1 1-2.6-6.1"/><path d="M21 4v4.5h-4.5"/>'),
  grid: S('<rect x="3.5" y="3.5" width="7" height="7" rx="1.5"/><rect x="13.5" y="3.5" width="7" height="7" rx="1.5"/><rect x="3.5" y="13.5" width="7" height="7" rx="1.5"/><rect x="13.5" y="13.5" width="7" height="7" rx="1.5"/>'),
  list: S('<path d="M8 6h13M8 12h13M8 18h13M3.5 6h.01M3.5 12h.01M3.5 18h.01"/>'),
  filter: S('<path d="M3.5 5h17l-6.5 8v6l-4 2v-8z"/>'),
  play: S('<path d="M7 4.5 19 12 7 19.5z"/>'),
  more: S('<circle cx="5.5" cy="12" r="1.4"/><circle cx="12" cy="12" r="1.4"/><circle cx="18.5" cy="12" r="1.4"/>'),
  clock: S('<circle cx="12" cy="12" r="9"/><path d="M12 7v5.2l3.2 2"/>'),
  pin: S('<path d="M9 3h6l-1 6 3.5 3.5H6.5L10 9z"/><path d="M12 12.5V21"/>'),
  undo: S('<path d="M4 9h11a5 5 0 0 1 0 10H9"/><path d="M4 9l4-4M4 9l4 4"/>'),
  book: S('<path d="M4 4.5A1.5 1.5 0 0 1 5.5 3H19v16H5.5A1.5 1.5 0 0 0 4 20.5z"/><path d="M4 17.5h15"/>'),
  wrap: S('<path d="M4 6h16M4 12h13a3 3 0 0 1 0 6h-3"/><path d="m7 15-3 3 3 3M4 18h6"/>'),
  hash: S('<path d="M5 9h14M5 15h14M10 4 8 20M16 4l-2 16"/>'),
  tag: S('<path d="M3.5 11.5V5a1.5 1.5 0 0 1 1.5-1.5h6.5L20 12l-8 8z"/><circle cx="7.8" cy="7.8" r="1.3"/>'),
  'arrow-up': S('<path d="M12 19V5M6 11l6-6 6 6"/>'),
  'arrow-down': S('<path d="M12 5v14M6 13l6 6 6-6"/>'),
  'arrow-left': S('<path d="M19 12H5M11 6l-6 6 6 6"/>'),
  'arrow-right': S('<path d="M5 12h14M13 6l6 6-6 6"/>'),
  layers: S('<path d="m12 3 9 5-9 5-9-5z"/><path d="m3 13 9 5 9-5"/>'),
  sparkle: S('<path d="M12 3.5 13.8 9l5.7 1.8-5.7 1.8L12 18.5l-1.8-5.9L4.5 10.8 10.2 9z"/><path d="M18.5 3v3M20 4.5h-3"/>'),
  bug: S('<rect x="7" y="7.5" width="10" height="12" rx="5"/><path d="M7 11H3.5M20.5 11H17M7 16H4M20 16h-3M9 7.5 7.5 4.5M15 7.5l1.5-3"/>'),
};

export function icon(name, cls = '') {
  const body = ICONS[name] || ICONS.file;
  return cls ? body.replace('<svg ', `<svg class="${cls}" `) : body;
}

export function hydrateIcons(root = document) {
  root.querySelectorAll('[data-icon]').forEach((el) => {
    if (el.dataset.iconDone) return;
    el.innerHTML = icon(el.dataset.icon);
    el.dataset.iconDone = '1';
  });
}

const FILE_KINDS = {
  markdown: { icon: 'markdown', color: 'var(--blue)', label: 'Markdown', hljs: 'markdown', cm: 'markdown' },
  code: { icon: 'code', color: 'var(--accent)', label: '源代码', hljs: null, cm: null },
  json: { icon: 'json', color: 'var(--amber)', label: 'JSON', hljs: 'json', cm: { name: 'javascript', json: true } },
  table: { icon: 'table', color: 'var(--green)', label: '表格', hljs: null, cm: null },
  image: { icon: 'image', color: 'var(--magenta)', label: '图片', hljs: null, cm: null },
  pdf: { icon: 'pdf', color: 'var(--red)', label: 'PDF', hljs: null, cm: null },
  doc: { icon: 'doc', color: 'var(--blue)', label: 'Word 文档', hljs: null, cm: null },
  sheet: { icon: 'table', color: 'var(--green)', label: 'Excel 表格', hljs: null, cm: null },
  slides: { icon: 'ppt', color: 'var(--orange)', label: '演示文稿', hljs: null, cm: null },
  html: { icon: 'html', color: 'var(--orange)', label: 'HTML', hljs: 'xml', cm: 'htmlmixed' },
  css: { icon: 'css', color: 'var(--blue)', label: 'CSS', hljs: 'css', cm: 'css' },
  js: { icon: 'js', color: 'var(--amber)', label: 'JavaScript', hljs: 'javascript', cm: 'javascript' },
  ts: { icon: 'ts', color: 'var(--blue)', label: 'TypeScript', hljs: 'typescript', cm: { name: 'javascript', typescript: true } },
  py: { icon: 'py', color: 'var(--green)', label: 'Python', hljs: 'python', cm: 'python' },
  shell: { icon: 'terminal', color: 'var(--green)', label: 'Shell', hljs: 'bash', cm: 'shell' },
  db: { icon: 'db', color: 'var(--violet)', label: '数据库', hljs: 'sql', cm: 'sql' },
  zip: { icon: 'zip', color: 'var(--violet)', label: '压缩包', hljs: null, cm: null },
  audio: { icon: 'music', color: 'var(--violet)', label: '音频', hljs: null, cm: null },
  video: { icon: 'video', color: 'var(--magenta)', label: '视频', hljs: null, cm: null },
  font: { icon: 'font', color: 'var(--txt-2)', label: '字体', hljs: null, cm: null },
  binary: { icon: 'binary', color: 'var(--txt-3)', label: '二进制', hljs: null, cm: null },
  notebook: { icon: 'notebook', color: 'var(--orange)', label: 'Notebook', hljs: null, cm: null },
  text: { icon: 'doc', color: 'var(--txt-2)', label: '文本', hljs: 'plaintext', cm: null },
  config: { icon: 'settings', color: 'var(--txt-2)', label: '配置', hljs: 'yaml', cm: 'yaml' },
  log: { icon: 'list', color: 'var(--txt-3)', label: '日志', hljs: null, cm: null },
  diff: { icon: 'split', color: 'var(--green)', label: '差异', hljs: 'diff', cm: 'diff' },
};

const EXT_MAP = {};
const put = (exts, kind, over = {}) => exts.split(' ').forEach((e) => { EXT_MAP[e] = { kind, ...over }; });

put('md markdown mdx mdown mkd', 'markdown');
put('txt text log nfo me', 'text');
put('json jsonc json5 geojson webmanifest ipynbmap', 'json');
put('ipynb', 'notebook');
put('csv tsv', 'table');
put('xls xlsx xlsm xlsb ods', 'sheet');
put('doc docx odt rtf', 'doc');
put('ppt pptx odp key', 'slides');
put('pdf', 'pdf');
put('png jpg jpeg gif webp bmp ico avif tif tiff heic icns', 'image');
put('svg', 'image', { renderer: 'svg' });
put('html htm xhtml vue svelte astro', 'html');
put('css scss sass less styl', 'css');
put('js mjs cjs jsx', 'js');
put('ts tsx mts cts', 'ts');
put('py pyw pyi', 'py');
put('sh bash zsh fish ps1 psm1 bat cmd', 'shell');
put('sql sqlite sqlite3 db', 'db');
put('zip jar war apk ipa ear', 'zip');
put('gz tar bz2 xz 7z rar tgz', 'zip', { compressed: true });
put('mp3 wav ogg flac m4a aac wma opus', 'audio');
put('mp4 mkv mov avi webm wmv flv m4v mpg mpeg', 'video');
put('ttf otf woff woff2 eot', 'font');
put('yaml yml toml ini cfg conf env properties editorconfig gitignore gitattributes npmrc', 'config');
put('xml xsl xslt plist rss atom csproj vbproj fsproj props targets manifest', 'code', { hljs: 'xml', cm: 'xml', icon: 'code', color: 'var(--orange)' });
put('c h', 'code', { hljs: 'c', cm: 'clike', icon: 'code', color: 'var(--blue)' });
put('cpp cc cxx hpp hh hxx', 'code', { hljs: 'cpp', cm: 'clike', icon: 'code', color: 'var(--blue)' });
put('cs', 'code', { hljs: 'csharp', cm: 'clike', icon: 'code', color: 'var(--violet)' });
put('java', 'code', { hljs: 'java', cm: 'clike', icon: 'code', color: 'var(--orange)' });
put('kt kts', 'code', { hljs: 'kotlin', cm: 'clike', icon: 'code', color: 'var(--violet)' });
put('go', 'code', { hljs: 'go', cm: 'go', icon: 'code', color: 'var(--accent)' });
put('rs', 'code', { hljs: 'rust', cm: 'rust', icon: 'code', color: 'var(--orange)' });
put('rb', 'code', { hljs: 'ruby', cm: 'ruby', icon: 'code', color: 'var(--red)' });
put('php', 'code', { hljs: 'php', cm: 'php', icon: 'code', color: 'var(--violet)' });
put('swift', 'code', { hljs: 'swift', cm: 'swift', icon: 'code', color: 'var(--orange)' });
put('dart', 'code', { hljs: 'dart', cm: 'dart', icon: 'code', color: 'var(--blue)' });
put('lua', 'code', { hljs: 'lua', cm: 'lua', icon: 'code', color: 'var(--blue)' });
put('r', 'code', { hljs: 'r', cm: 'r', icon: 'code', color: 'var(--blue)' });
put('pl pm', 'code', { hljs: 'perl', cm: 'perl', icon: 'code', color: 'var(--blue)' });
put('ex exs', 'code', { hljs: 'elixir', cm: 'elixir', icon: 'code', color: 'var(--violet)' });
put('hs', 'code', { hljs: 'haskell', cm: 'haskell', icon: 'code', color: 'var(--violet)' });
put('scala', 'code', { hljs: 'scala', cm: 'clike', icon: 'code', color: 'var(--red)' });
put('vue', 'html', { hljs: 'xml', cm: 'vue' });
put('graphql gql', 'code', { hljs: 'graphql', cm: 'graphql', icon: 'code', color: 'var(--magenta)' });
put('proto', 'code', { hljs: 'protobuf', cm: 'protobuf', icon: 'code', color: 'var(--blue)' });
put('dockerfile containerfile', 'code', { hljs: 'dockerfile', cm: 'dockerfile', icon: 'code', color: 'var(--blue)' });
put('makefile mk', 'code', { hljs: 'makefile', cm: 'makefile', icon: 'code', color: 'var(--txt-2)' });
put('cmake', 'code', { hljs: 'cmake', cm: 'cmake', icon: 'code', color: 'var(--txt-2)' });
put('diff patch', 'diff');
put('lock', 'text', { icon: 'lock', color: 'var(--txt-3)' });
put('exe dll so dylib bin dat o obj class pyc wasm', 'binary');

const NAME_MAP = {
  dockerfile: EXT_MAP.dockerfile,
  makefile: EXT_MAP.makefile,
  'cmakelists.txt': EXT_MAP.cmake,
  '.gitignore': EXT_MAP.config,
  '.env': EXT_MAP.config,
  license: { kind: 'text', icon: 'book', color: 'var(--txt-2)' },
  readme: { kind: 'markdown' },
};

// Kinds whose content is text and can therefore be shown/edited in the source
// editor. Everything else (PDF, Office, archives, media, binaries...) is
// preview-only and must not expose source/split affordances.
const TEXTUAL_KINDS = new Set([
  'markdown', 'code', 'json', 'table', 'html', 'css', 'js', 'ts', 'py',
  'shell', 'db', 'config', 'log', 'diff', 'text', 'notebook',
]);

export function isTextKind(kind) {
  return TEXTUAL_KINDS.has(kind);
}

export function isTextFile(name, ext) {
  return isTextKind(fileKind(name, ext).kind);
}

// Windows scripts that FileMeow hands to the OS shell instead of opening as
// text: a plain open (explorer click, recents, quick open, drop, "open with")
// must behave like an Explorer double click. Keep in sync with RUN_FILE_EXTS in
// electron/main.cjs — the main process re-validates every run request.
const RUNNABLE_EXTS = new Set(['bat', 'cmd']);

export function isRunnableFile(name) {
  const lower = String(name || '').toLowerCase();
  const dot = lower.lastIndexOf('.');
  return dot > -1 && RUNNABLE_EXTS.has(lower.slice(dot + 1));
}

export function fileKind(name, ext, isDir = false) {
  if (isDir) return { kind: 'dir', icon: 'folder', color: 'var(--amber)', label: '文件夹' };
  const lower = String(name || '').toLowerCase();
  const base = lower.replace(/\.[^.]+$/, '');
  let hit = NAME_MAP[lower] || NAME_MAP[base] || EXT_MAP[ext];
  if (!hit) hit = { kind: 'text' };
  const meta = FILE_KINDS[hit.kind] || FILE_KINDS.text;
  return {
    kind: hit.kind,
    icon: hit.icon || meta.icon,
    color: hit.color || meta.color,
    label: hit.label || meta.label,
    hljs: hit.hljs !== undefined ? hit.hljs : meta.hljs,
    cm: hit.cm !== undefined ? hit.cm : meta.cm,
    renderer: hit.renderer || null,
    compressed: !!hit.compressed,
  };
}
