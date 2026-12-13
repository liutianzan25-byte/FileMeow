const enc = encodeURIComponent;

async function req(url, opts = {}) {
  const res = await fetch(url, {
    ...opts,
    headers: { 'content-type': 'application/json', ...(opts.headers || {}) },
  });
  const ct = res.headers.get('content-type') || '';
  const data = ct.includes('json') ? await res.json() : await res.text();
  if (!res.ok) {
    const err = new Error((data && data.error) || `请求失败 (${res.status})`);
    err.status = res.status;
    err.data = data;
    throw err;
  }
  return data;
}

export const api = {
  bootstrap: () => req('/api/bootstrap'),
  config: (patch) => (patch ? req('/api/config', { method: 'POST', body: JSON.stringify(patch) }) : req('/api/config')),
  list: (p, hidden = false) => req(`/api/list?path=${enc(p)}${hidden ? '&hidden=1' : ''}`),
  file: (p) => req(`/api/file?path=${enc(p)}`),
  rawUrl: (p) => `/api/raw?path=${enc(p)}`,
  save: (payload) => req('/api/save', { method: 'POST', body: JSON.stringify(payload) }),
  rename: (p, to) => req('/api/rename', { method: 'POST', body: JSON.stringify({ path: p, to }) }),
  duplicate: (p) => req('/api/duplicate', { method: 'POST', body: JSON.stringify({ path: p }) }),
  remove: (p, permanent = false) => req('/api/delete', { method: 'POST', body: JSON.stringify({ path: p, permanent }) }),
  search: (root, q, limit = 300) => req(`/api/search?root=${enc(root)}&q=${enc(q)}&limit=${limit}`),
  grep: (root, q, opts = {}) => req(`/api/grep?root=${enc(root)}&q=${enc(q)}&limit=${opts.limit || 200}${opts.regex ? '&regex=1' : ''}${opts.case ? '&case=1' : ''}`),
  reveal: (p) => req('/api/reveal', { method: 'POST', body: JSON.stringify({ path: p }) }),
  watch: (paths, unwatch = []) => req('/api/watch', { method: 'POST', body: JSON.stringify({ paths, unwatch }) }),
  pickFolder: () => req('/api/pick-folder', { method: 'POST', body: '{}' }),
  // Hosts without window.peekDesktop (WebView2 / plain browser) use the local
  // service for the native dialogs: the C# host owns OpenFileDialog/SaveFileDialog.
  pickFile: () => req('/api/pick-file', { method: 'POST', body: '{}' }),
  newFile: (type) => req('/api/new-file', { method: 'POST', body: JSON.stringify({ type }) }),
  officeTheme: (theme) => req('/api/office/theme', { method: 'POST', body: JSON.stringify({ theme }) }),
  events: () => new EventSource('/api/events'),
};