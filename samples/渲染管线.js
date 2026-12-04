import { fileKind } from './icons.js';

const REGISTRY = new Map();

export function register(kind, renderer) {
  if (REGISTRY.has(kind)) console.warn(`覆盖渲染器: ${kind}`);
  REGISTRY.set(kind, renderer);
}

export async function render(tab, ctx) {
  const kind = fileKind(tab.name, tab.ext).kind;
  const fn = REGISTRY.get(kind) ?? REGISTRY.get('code');
  const controller = new AbortController();
  try {
    return await fn({ ...ctx, signal: controller.signal });
  } catch (err) {
    if (err.name === 'AbortError') return null;
    throw err;
  }
}

register('markdown', async (ctx) => {
  const html = marked.parse(ctx.text);
  return { html, outline: collectHeadings(html) };
});
