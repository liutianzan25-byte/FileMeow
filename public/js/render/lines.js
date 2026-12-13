// FileMeow — lazy per-line HTML for the code preview.
//
// highlight.js returns one HTML string for the whole file.  The preview used to
// pre-split it into an array with one entry per line, which is a second copy of
// the file (as markup, so often larger than the file) held for as long as the
// tab is open.  Splitting lazily keeps only the line currently being rendered.
//
// Splitting still has to be correct across line breaks: highlight.js opens
// <span> tags that can span many lines, so every emitted line closes the open
// tags and the next line reopens them.

/**
 * Yield one HTML line at a time from a highlighted document.
 * @param {string} html highlight.js output.
 */
export function* splitHighlightedLines(html) {
  const open = [];
  let cur = '';
  const tokens = String(html ?? '').split(/(<[^>]+>)/g);
  for (const tok of tokens) {
    if (!tok) continue;
    if (tok.startsWith('<')) {
      const isClose = tok.startsWith('</');
      const nameMatch = /^<\/?([a-zA-Z0-9]+)/.exec(tok);
      const selfClose = /\/>$/.test(tok) || /^<(br|hr|img|input)/i.test(tok);
      if (isClose) {
        for (let s = open.length - 1; s >= 0; s--) {
          if (open[s].name === nameMatch?.[1]) { open.splice(s, 1); break; }
        }
      }
      cur += tok;
      if (!isClose && !selfClose && nameMatch) open.push({ name: nameMatch[1], tag: tok });
      continue;
    }
    const parts = tok.split('\n');
    for (let i = 0; i < parts.length; i++) {
      if (i > 0) {
        let closed = cur;
        for (let s = open.length - 1; s >= 0; s--) closed += `</${open[s].name}>`;
        yield closed;
        cur = open.map((entry) => entry.tag).join('');
      }
      cur += parts[i];
    }
  }
  yield cur;
}

/**
 * Build a sequential line provider.
 *
 * `html` is the highlighted markup (or null for plain text); `plain` is the raw
 * line array; `escape` turns a raw line into HTML.  Calling the returned
 * function yields the next line's markup, or null when the source is exhausted.
 *
 * @param {{html?: string|null, plain: string[], escape: (s: string) => string}} opts
 * @returns {() => string|null}
 */
export function createLineSource({ html, plain, escape }) {
  if (html) {
    const gen = splitHighlightedLines(html);
    return () => {
      const next = gen.next();
      return next.done ? null : next.value;
    };
  }
  let index = 0;
  return () => (index < plain.length ? escape(plain[index++]) : null);
}
