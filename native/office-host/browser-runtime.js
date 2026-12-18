// Injected into the WebView2 document before the editor's module scripts.
// It exposes the same preload API shapes as Electron's contextBridge and
// transports synchronous-looking ipcRenderer.invoke/send calls over the
// loopback Office edit host.
(function () {
  if (window.__filemeowPreloadInstalled) return;
  window.__filemeowPreloadInstalled = true;
  var KIND = location.pathname.indexOf('/slides.html') >= 0 ? 'slides' : 'sheets';
  var PAGE = new URLSearchParams(location.search).get('hostPage') || '';

  function bytesToBase64(bytes) {
    var s = '';
    for (var i = 0; i < bytes.length; i += 0x8000) {
      s += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
    }
    return btoa(s);
  }
  function base64ToBytes(b64) {
    var s = atob(b64 || '');
    var out = new Uint8Array(s.length);
    for (var i = 0; i < s.length; i++) out[i] = s.charCodeAt(i);
    return out;
  }
  function enc(value) {
    if (value === null || value === undefined || typeof value === 'string' || typeof value === 'number' || typeof value === 'boolean') return value;
    var tag = Object.prototype.toString.call(value);
    if (tag === '[object ArrayBuffer]') return { __filemeowBytes: bytesToBase64(new Uint8Array(value)) };
    if (ArrayBuffer.isView(value)) return { __filemeowBytes: bytesToBase64(new Uint8Array(value.buffer, value.byteOffset, value.byteLength)) };
    if (value instanceof Date) return value.toISOString();
    if (Array.isArray(value)) return value.map(enc);
    if (typeof value === 'object') {
      var out = {};
      for (var k in value) if (Object.prototype.hasOwnProperty.call(value, k)) out[k] = enc(value[k]);
      return out;
    }
    return value;
  }
  function dec(value) {
    if (value === null || value === undefined) return value;
    if (typeof value === 'string') {
      // genoffice-slide-media:// is an Electron custom protocol.  Inside
      // WebView2, point the same URL at the edit host's media bridge instead.
      if (value.indexOf('genoffice-slide-media://') === 0) {
        return '/api/office/media?url=' + encodeURIComponent(value);
      }
      return value;
    }
    if (Array.isArray(value)) return value.map(dec);
    if (typeof value === 'object') {
      if (typeof value.__filemeowBytes === 'string') return base64ToBytes(value.__filemeowBytes);
      for (var k in value) if (Object.prototype.hasOwnProperty.call(value, k)) value[k] = dec(value[k]);
    }
    return value;
  }
  function endpoint(route) {
    return route + '?page=' + encodeURIComponent(PAGE) + '&kind=' + KIND;
  }
  function rpc(channel, args) {
    return fetch(endpoint('/api/office/rpc'), {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ channel: channel, args: enc(args || []) }),
    }).then(function (r) {
      return r.text();
    }).then(function (text) {
      var data;
      try { data = JSON.parse(text); } catch (e) { throw new Error('Office RPC 返回异常：' + text.slice(0, 200)); }
      if (!data || data.ok !== true) throw new Error((data && data.error) || ('Office RPC 失败：' + channel));
      return dec(data.result);
    });
  }
  function send(channel, args) {
    fetch(endpoint('/api/office/send'), {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ channel: channel, args: enc(args || []) }),
    }).catch(function (err) { console.error('[filemeow office send]', channel, err); });
  }
  var listeners = new Map();
  function addListener(channel, fn) {
    var list = listeners.get(channel);
    if (!list) listeners.set(channel, (list = []));
    list.push(fn);
  }
  function removeListener(channel, fn) {
    var list = listeners.get(channel);
    if (!list) return;
    var i = list.indexOf(fn);
    if (i >= 0) list.splice(i, 1);
  }
  var source = new EventSource(endpoint('/api/office/events'));
  source.onmessage = function (ev) {
    var msg;
    try { msg = JSON.parse(ev.data); } catch (e) { return; }
    if (msg.channel === '__filemeow:exec') {
      var requestId = msg.args && msg.args[0];
      var code = msg.args && msg.args[1];
      window.__filemeowLastExec = { id: requestId, state: 'received' };
      var runWhenPageReady = function () {
        // Electron queues executeJavaScript until the renderer exists.  The
        // injected bridge starts at document-start, so wait for the app module
        // (and its canvas font measurement hook) before evaluating host code.
        if (document.readyState !== 'complete'
            || (KIND === 'slides' && typeof window.__genOfficeMeasureFontWidths !== 'function')) {
          window.__filemeowLastExec.state = 'waiting';
          setTimeout(runWhenPageReady, 100);
          return;
        }
        window.__filemeowLastExec.state = 'running';
        Promise.resolve().then(function () { return (0, eval)(code); }).then(function (result) {
          window.__filemeowLastExec.state = 'resolved';
          return fetch(endpoint('/api/office/js-result'), {
            method: 'POST', headers: { 'content-type': 'application/json' },
            body: JSON.stringify({ id: requestId, ok: true, result: enc(result) }),
          });
        }).catch(function (err) {
          window.__filemeowLastExec.state = 'failed';
          window.__filemeowLastExec.error = String((err && err.stack) || err);
          return fetch(endpoint('/api/office/js-result'), {
            method: 'POST', headers: { 'content-type': 'application/json' },
            body: JSON.stringify({ id: requestId, ok: false, error: String((err && err.stack) || err) }),
          });
        });
      };
      runWhenPageReady();
      return;
    }
    var list = listeners.get(msg.channel);
    if (!list) return;
    var args = [{}].concat(Array.isArray(msg.args) ? msg.args : []);
    for (var i = 0; i < list.length; i++) {
      try { list[i].apply(null, args); } catch (err) { console.error('[filemeow office event]', msg.channel, err); }
    }
  };

  var electron = {
    contextBridge: {
      exposeInMainWorld: function (name, api) {
        try { Object.defineProperty(window, name, { value: api, configurable: true, enumerable: true }); }
        catch (e) { window[name] = api; }
      },
    },
    ipcRenderer: {
      invoke: function (channel) { return rpc(channel, Array.prototype.slice.call(arguments, 1)); },
      send: function (channel) { send(channel, Array.prototype.slice.call(arguments, 1)); },
      sendSync: function () { return undefined; },
      on: function (channel, fn) { addListener(channel, fn); return this; },
      addListener: function (channel, fn) { addListener(channel, fn); return this; },
      once: function (channel, fn) {
        var wrapped = function () { removeListener(channel, wrapped); fn.apply(null, arguments); };
        addListener(channel, wrapped); return this;
      },
      removeListener: function (channel, fn) { removeListener(channel, fn); return this; },
      removeAllListeners: function (channel) { listeners.delete(channel); return this; },
      emit: function () { return false; },
    },
    webFrame: {
      isWordMisspelled: function () { return false; },
      getWordSuggestions: function () { return []; },
      setZoomFactor: function () {},
      getZoomFactor: function () { return 1; },
    },
    webUtils: {
      getPathForFile: function (file) { return (file && (file.path || file.name)) || ''; },
    },
  };
  function fakeRequire(name) {
    if (name === 'electron') return electron;
    throw new Error('Unsupported preload dependency: ' + name);
  }

  /*__FILEMEOW_PRELOAD__*/
})();
