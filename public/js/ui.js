import { el, $, esc, clamp } from './util.js';
import { icon } from './icons.js';

/* ------------------------------------------------------------------ toasts */
const toastHost = () => $('#toasts');

export function toast(title, { msg = '', kind = 'info', timeout = 3600, action = null } = {}) {
  const icoName = kind === 'error' ? 'alert' : kind === 'warn' ? 'alert' : kind === 'success' ? 'check' : 'info';
  const node = el('div', { class: `toast is-${kind}` },
    el('span', { class: 'toast-ico', html: icon(icoName) }),
    el('div', { class: 'toast-body' },
      el('div', { class: 'toast-title', text: title }),
      msg ? el('div', { class: 'toast-msg', text: msg }) : null,
    ),
    action ? el('button', {
      class: 'btn btn-sm toast-act',
      text: action.label,
      onclick: () => { action.run(); dismiss(); },
    }) : null,
  );
  toastHost().append(node);
  let done = false;
  const dismiss = () => {
    if (done) return;
    done = true;
    clearTimeout(timer);
    node.classList.add('is-out');
    setTimeout(() => node.remove(), 200);
  };
  const timer = timeout > 0 ? setTimeout(dismiss, timeout) : null;
  node.addEventListener('click', (e) => { if (e.target === node || e.target.closest('.toast-body')) dismiss(); });
  while (toastHost().children.length > 4) toastHost().firstElementChild.remove();
  return dismiss;
}

/* ------------------------------------------------------------------ context menu */
let ctxCleanup = null;

export function ctxMenu(x, y, items) {
  closeCtx();
  const host = $('#ctxmenu');
  host.innerHTML = '';
  for (const item of items) {
    if (item === '-' || item.sep) { host.append(el('div', { class: 'ctx-sep' })); continue; }
    if (item.label && !item.run) { host.append(el('div', { class: 'ctx-label', text: item.label })); continue; }
    const btn = el('button', {
      class: `ctx-item${item.danger ? ' is-danger' : ''}`,
      onclick: (e) => { e.stopPropagation(); closeCtx(); item.run?.(); },
    },
      item.icon ? el('span', { html: icon(item.icon), style: { display: 'grid', placeItems: 'center' } }) : el('span', { style: { width: '14px' } }),
      el('span', { text: item.text }),
      item.hint ? el('span', { class: 'hint', text: item.hint }) : null,
    );
    if (item.disabled) { btn.disabled = true; btn.style.opacity = '.35'; btn.style.pointerEvents = 'none'; }
    host.append(btn);
  }
  host.hidden = false;
  document.body.classList.add('ctx-open');
  host.style.left = '0px';
  host.style.top = '0px';
  const r = host.getBoundingClientRect();
  host.style.left = `${clamp(x, 6, window.innerWidth - r.width - 8)}px`;
  host.style.top = `${clamp(y, 6, window.innerHeight - r.height - 8)}px`;

  const onDown = (e) => { if (!host.contains(e.target)) closeCtx(); };
  const onKey = (e) => { if (e.key === 'Escape') closeCtx(); };
  const onScroll = () => closeCtx();
  const onBlur = () => closeCtx();
  setTimeout(() => {
    document.addEventListener('pointerdown', onDown, true);
    document.addEventListener('keydown', onKey);
    window.addEventListener('resize', onScroll);
    window.addEventListener('blur', onBlur);
    document.addEventListener('scroll', onScroll, true);
  }, 0);
  ctxCleanup = () => {
    document.body.classList.remove('ctx-open');
    document.removeEventListener('pointerdown', onDown, true);
    document.removeEventListener('keydown', onKey);
    window.removeEventListener('resize', onScroll);
    window.removeEventListener('blur', onBlur);
    document.removeEventListener('scroll', onScroll, true);
  };
}

export function closeCtx() {
  const host = $('#ctxmenu');
  host.hidden = true;
  host.innerHTML = '';
  document.body.classList.remove('ctx-open');
  ctxCleanup?.();
  ctxCleanup = null;
}

/* ------------------------------------------------------------------ modal */
export function modal({ title, desc = '', body = null, actions = [], width = 520, onMount = null }) {
  return new Promise((resolve) => {
    const root = $('#modal-root');
    const scrim = $('#scrim');
    root.innerHTML = '';
    root.hidden = false;
    scrim.hidden = false;

    const close = (value) => {
      root.hidden = true;
      root.innerHTML = '';
      if ($('#palette').hidden) scrim.hidden = true;
      document.removeEventListener('keydown', onKey);
      resolve(value);
    };
    const onKey = (e) => {
      if (e.key === 'Escape') { e.stopPropagation(); close(null); }
      if (e.key === 'Enter' && e.target.tagName !== 'TEXTAREA') {
        const primary = actions.find((a) => a.primary);
        if (primary) { e.preventDefault(); close(primary.value ?? true); }
      }
    };

    const box = el('div', { class: 'modal', style: { width: `min(${width}px, 100%)` } },
      el('div', { class: 'modal-head' },
        el('h3', { text: title }),
        desc ? el('p', { html: desc }) : null,
      ),
      el('div', { class: 'modal-body' }),
      actions.length ? el('div', { class: 'modal-foot' },
        actions.map((a) => el('button', {
          class: `btn${a.primary ? ' btn-primary' : ''}${a.danger ? ' btn-danger' : ''}`,
          text: a.label,
          onclick: () => close(a.value ?? a.label),
        })),
      ) : null,
    );
    const bodyHost = box.querySelector('.modal-body');
    if (typeof body === 'string') bodyHost.innerHTML = body;
    else if (body) bodyHost.append(body);
    root.append(box);
    scrim.onclick = () => close(null);
    document.addEventListener('keydown', onKey);
    onMount?.(bodyHost, close);
    const focusable = box.querySelector('input, textarea, select, button.btn-primary');
    setTimeout(() => focusable?.focus(), 30);
  });
}

export function confirmDialog(title, desc, { confirmLabel = '确定', danger = false } = {}) {
  return modal({
    title,
    desc,
    actions: [
      { label: '取消', value: false },
      { label: confirmLabel, value: true, primary: !danger, danger },
    ],
  }).then((v) => v === true);
}

export function promptDialog(title, desc, { value = '', placeholder = '', label = '', validate = null } = {}) {
  let input;
  let error;
  return modal({
    title,
    desc,
    body: el('div', {},
      el('div', { class: 'form-row' },
        label ? el('label', { text: label }) : null,
        input = el('input', { class: 'field', value, placeholder, spellcheck: 'false' }),
      ),
      error = el('div', { class: 'form-hint', style: { color: 'var(--red)', minHeight: '16px' } }),
    ),
    actions: [{ label: '取消', value: null }, { label: '确定', value: '__ok__', primary: true }],
    onMount: (host, close) => {
      const btn = host.parentElement.querySelector('.btn-primary');
      btn.onclick = () => {
        const v = input.value.trim();
        const problem = validate ? validate(v) : (v ? null : '不能为空');
        if (problem) { error.textContent = problem; input.focus(); return; }
        close(v);
      };
      input.addEventListener('input', () => { error.textContent = ''; });
    },
  }).then((v) => (v === '__ok__' ? null : v));
}

/* ------------------------------------------------------------------ misc */
export function spinnerBlock(text = '加载中…') {
  return el('div', { class: 'loading-block' }, el('div', { class: 'spinner spinner-lg' }), el('div', { text }));
}

export function errorBlock(title, message, actions = []) {
  return el('div', { class: 'error-block' },
    el('h3', { html: `${icon('alert')}<span>${esc(title)}</span>` }),
    el('p', { text: message }),
    el('div', {}, actions.map((a) => el('button', {
      class: `btn${a.primary ? ' btn-primary' : ''}`,
      text: a.label,
      onclick: () => a.run?.(),
    }))),
  );
}

export function emptyState(title, msg) {
  return el('div', { class: 'side-empty' }, el('strong', { text: title }), el('span', { text: msg }));
}