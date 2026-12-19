// Packaged WebView2 compatibility bridge for the native Word editor.
// WebView2 replacement for the Electron preload: defines window.wordDesktop
// and window.openDeskOfficeWordHostBridge on top of /api/office/rpc.
(function () {
  if (window.__fpWordDesktop) return;
  var BASE = location.origin;
  function encode(value) {
    if (!value) return value;
    if (value instanceof ArrayBuffer) return { $b64: toBase64(new Uint8Array(value)) };
    if (ArrayBuffer.isView(value)) return { $b64: toBase64(new Uint8Array(value.buffer, value.byteOffset, value.byteLength)) };
    // Cross-realm buffers (another frame or a worker) fail instanceof.
    var tag = Object.prototype.toString.call(value);
    if (tag === '[object ArrayBuffer]' || tag === '[object SharedArrayBuffer]') {
      return { $b64: toBase64(new Uint8Array(value)) };
    }
    return value;
  }
  function toBase64(bytes) {
    var s = "";
    for (var i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
    return btoa(s);
  }
  function rpc(channel, args) {
    return fetch(BASE + '/api/office/rpc', {
      method: 'POST', headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ channel: channel, args: (args || []).map(encode) })
    }).then(function (r) { return r.json(); }).then(function (data) {
      if (!data || data.ok !== true) throw new Error((data && data.error) || 'office rpc failed');
      return data.result;
    });
  }
  var handlers = {};
  // Per-frame token: several Office tabs can be booting at once, so the host
  // keys pending opens by token instead of one global slot.
  var FP_TOKEN = (new URLSearchParams(location.search).get('fpToken')) || ('t' + Math.random().toString(36).slice(2));
  function subscribe(channel, handler) {
    (handlers[channel] = handlers[channel] || []).push(handler);
    return function () {
      var list = handlers[channel] || [];
      var i = list.indexOf(handler);
      if (i >= 0) list.splice(i, 1);
    };
  }
  var source = new EventSource(BASE + '/api/office/events');
  source.onmessage = function (event) {
    var msg;
    try { msg = JSON.parse(event.data); } catch (e) { return; }
    var list = handlers[msg.channel] || [];
    for (var i = 0; i < list.length; i++) { try { list[i](msg.payload); } catch (e) {} }
  };

  var api = {
    getLanguage: function () { return rpc('app:get-language', [].slice.call(arguments)); },
    listFontFamilies: function () { return rpc('office:list-font-families', [].slice.call(arguments)); },
    getSystemLocale: function () { return rpc('docs:system-locale', [].slice.call(arguments)); },
    onLanguageChanged: function (handler) { return subscribe('app:language-changed', handler); },
    getTheme: function () { return rpc('app:get-theme', [].slice.call(arguments)); },
    onThemeChanged: function (handler) { return subscribe('app:theme-changed', handler); },
    getDocumentTheme: function () { return rpc('app:get-document-theme', [].slice.call(arguments)); },
    onDocumentThemeChanged: function (handler) { return subscribe('app:document-theme-changed', handler); },
    getAutoSaveDefault: function () { return rpc('app:get-auto-save-default', [].slice.call(arguments)); },
    onAutoSaveDefaultChanged: function (handler) { return subscribe('app:auto-save-default-changed', handler); },
    getAuthorName: function () { return rpc('app:get-author-name', [].slice.call(arguments)); },
    onAuthorNameChanged: function (handler) { return subscribe('app:author-name-changed', handler); },
    getAiPanelPrefs: function () { return rpc('app:get-ai-panel-prefs', [].slice.call(arguments)); },
    setAiPanelPrefs: function () { return rpc('app:set-ai-panel-prefs', [].slice.call(arguments)); },
    onAiPanelPrefsChanged: function (handler) { return subscribe('app:ai-panel-prefs-changed', handler); },
    onChromePressed: function (handler) { return subscribe('app:chrome-pressed', handler); },
    zoteroCommand: function () { return rpc('zotero:command', [].slice.call(arguments)); },
    onZoteroRequest: function (handler) { return subscribe('zotero:request', handler); },
    respondToZotero: function () { rpc('zotero:response', [].slice.call(arguments)).catch(function () {}); },
    openDocx: function () { return rpc('docs:open', [].slice.call(arguments)); },
    openDocxPath: function () { return rpc('docs:open-path', [].slice.call(arguments)); },
    acceptExternalDocx: function () { return rpc('docs:accept-external-file', [].slice.call(arguments)); },
    onExternalFileChange: function () { return function () {}; },
    confirmDocumentReplace: function () { return rpc('docs:confirm-document-replace', [].slice.call(arguments)); },
    convertAltChunkHtml: function () { return rpc('docs:altchunk-html-to-docx', [].slice.call(arguments)); },
    openDocxDecrypt: function () { return rpc('docs:open-decrypt', [].slice.call(arguments)); },
    setDocPassword: function () { return rpc('docs:set-password', [].slice.call(arguments)); },
    docPasswordIntentRevision: function () { return rpc('docs:password-intent-revision', [].slice.call(arguments)); },
    discardDocPasswordIntents: function () { return rpc('docs:discard-password-intents', [].slice.call(arguments)); },
    consumePendingOpenDocx: function () { return rpc('docs:consume-pending-open', [FP_TOKEN]); },
    consumeNewBlankDoc: function () { return rpc('docs:consume-new-blank', [].slice.call(arguments)); },
    consumeAiDocContent: function () { return rpc('docs:consume-ai-doc-content', [].slice.call(arguments)); },
    consumeHeadlessExport: function () { return rpc('docs:consume-headless-export', [].slice.call(arguments)); },
    headlessExportDone: function () { rpc('docs:headless-export-done', [].slice.call(arguments)).catch(function () {}); },
    createDocument: function () { return rpc('docs:create-document', [].slice.call(arguments)); },
    onOpenDocx: function (handler) { return subscribe('docs:opened', handler); },
    onRenamedDocx: function (handler) { return subscribe('docs:renamed', handler); },
    saveDocx: function () { return rpc('docs:save', [].slice.call(arguments)); },
    writeRecoveryCopy: function () { return rpc('docs:write-recovery', [].slice.call(arguments)); },
    onTeardown: function (handler) { return subscribe('docs:teardown', handler); },
    respellKick: function () { return rpc('docs:respell-kick', [].slice.call(arguments)); },
    spellDiag: function () { rpc('docs:spell-diag', [].slice.call(arguments)).catch(function () {}); },
    armContextMenu: function () { rpc('docs:context-menu-arm', [].slice.call(arguments)).catch(function () {}); },
    claimContextMenu: function () { return 0; },
    onContextMenuRequest: function (handler) { return subscribe('docs:context-menu', handler); },
    spellAddWord: function () { return rpc('docs:spell-add-word', [].slice.call(arguments)); },
    spellIgnoreWord: function () { return rpc('docs:spell-ignore-word', [].slice.call(arguments)); },
    spellReplace: function () { return rpc('docs:spell-replace', [].slice.call(arguments)); },
    spellLanguages: function () { return rpc('docs:spell-languages', [].slice.call(arguments)); },
    spellSetLanguages: function () { return rpc('docs:spell-set-languages', [].slice.call(arguments)); },
    saveDocxAs: function () { return rpc('docs:save-as', [].slice.call(arguments)); },
    saveDocxNew: function () { return rpc('docs:save-new', [].slice.call(arguments)); },
    saveDocxTo: function () { return rpc('docs:save-to', [].slice.call(arguments)); },
    onMcpCommand: function (handler) { return subscribe('docs:mcp-command', handler); },
    reportMcpResult: function () { rpc('docs:mcp-result', [].slice.call(arguments)).catch(function () {}); },
    signalMcpReady: function () { rpc('docs:mcp-ready', [].slice.call(arguments)).catch(function () {}); },
    getRecentFiles: function () { return rpc('docs:recent', [].slice.call(arguments)); },
    pickImage: function () { return rpc('docs:pick-image', [].slice.call(arguments)); },
    pickMergeDataSource: function () { return rpc('docs:merge-data-source', [].slice.call(arguments)); },
    writeMergeOutput: function () { return rpc('docs:merge-output', [].slice.call(arguments)); },
    fontMetrics: function () { return rpc('docs:font-metrics', [].slice.call(arguments)); },
    print: function () { return rpc('docs:print', [].slice.call(arguments)); },
    listPrinters: function () { return rpc('docs:printers', [].slice.call(arguments)); },
    exportPdf: function () { return rpc('docs:export-pdf', [].slice.call(arguments)); },
    exportHtml: function () { return rpc('docs:export-html', [].slice.call(arguments)); },
    exportMarkdown: function () { return rpc('docs:export-markdown', [].slice.call(arguments)); },
    printPdfBuffer: function () { return rpc('docs:print-pdf-buffer', [].slice.call(arguments)); },
    saveMergedPdf: function () { return rpc('docs:save-merged-pdf', [].slice.call(arguments)); },
    pickExportImagesTarget: function () { return rpc('docs:pick-export-images-target', [].slice.call(arguments)); },
    takeExportPdf: function () { return rpc('docs:take-export-pdf', [].slice.call(arguments)); },
    writeExportImage: function () { return rpc('docs:write-export-image', [].slice.call(arguments)); },
    saveImageAs: function () { return rpc('docs:save-image-as', [].slice.call(arguments)); },
    onViewImage: function () { return function () {}; },
    getAiSettings: function () { return rpc('ai:get-settings', [].slice.call(arguments)); },
    setAiSettings: function () { return rpc('ai:set-settings', [].slice.call(arguments)); },
    onAiSettingsChanged: function (handler) { return subscribe('ai:settings-changed', handler); },
    openAiModelSettings: function () { return rpc('ai:open-model-settings', [].slice.call(arguments)); },
    openSkillsSettings: function () { return rpc('ai:open-skills-settings', [].slice.call(arguments)); },
    aiChat: function () { return rpc('ai:chat', [].slice.call(arguments)); },
    aiStream: function () { return rpc('ai:stream', [].slice.call(arguments)); },
    skillsList: function () { return rpc('ai:skills-list', [].slice.call(arguments)); },
    skillText: function () { return rpc('ai:skill-text', [].slice.call(arguments)); },
    runCli: function () { return rpc('ai:run-cli', [].slice.call(arguments)); },
    aiStreamCancel: function () { return rpc('ai:stream-cancel', [].slice.call(arguments)); },
    aiGskStatus: function () { return rpc('ai:gsk-status', [].slice.call(arguments)); },
    aiGskLogin: function () { return rpc('ai:gsk-login', [].slice.call(arguments)); },
    webSearch: function () { return rpc('ai:web-search', [].slice.call(arguments)); },
    imageSearch: function () { return rpc('ai:image-search', [].slice.call(arguments)); },
    analyzeMedia: function () { return rpc('docs:analyze-media', [].slice.call(arguments)); },
    fetchImage: function () { return rpc('ai:fetch-image', [].slice.call(arguments)); },
    aiGenerateImage: function () { return rpc('docs:ai-generate-image', [].slice.call(arguments)); },
    pickAttachments: function () { return rpc('files:pick', [].slice.call(arguments)); },
    addAttachmentPaths: function () { return rpc('files:add', [].slice.call(arguments)); },
    addPastedImage: function () { return rpc('files:add-pasted-image', [].slice.call(arguments)); },
    copyImageToClipboard: function () { return rpc('docs:copy-image-to-clipboard', [].slice.call(arguments)); },
    readAttachment: function () { return rpc('files:read', [].slice.call(arguments)); },
    readAttachmentImage: function () { return rpc('files:read-image', [].slice.call(arguments)); },
    kbList: function () { return rpc('kb:list', [].slice.call(arguments)); },
    kbSearch: function () { return rpc('kb:search', [].slice.call(arguments)); },
    kbRead: function () { return rpc('kb:read', [].slice.call(arguments)); },
    getPathForFile: function () { return ''; },
    openNewTab: function () { return rpc('win:new', [].slice.call(arguments)); },
    openSourcePath: function () { return rpc('home:open-path', [].slice.call(arguments)); },
    listDocsTabs: function () { return rpc('win:list', [].slice.call(arguments)); },
    focusDocsTab: function () { return rpc('win:focus', [].slice.call(arguments)); },
    onAiStream: function (handler) { return subscribe('ai:stream-chunk', handler); },
    onMenuCommand: function (handler) { return subscribe('menu:command', handler); },
    onCloseCheck: function (handler) { return subscribe('docs:close-check', handler); },
    reportViewMenuState: function () { rpc('docs:view-menu-state', [].slice.call(arguments)).catch(function () {}); },
    reportCloseCheck: function () { rpc('docs:close-check-result', [].slice.call(arguments)).catch(function () {}); },
    onCloseSaveRequest: function (handler) { return subscribe('docs:close-save-request', handler); },
    reportCloseSaveResult: function () { rpc('docs:close-save-result', [].slice.call(arguments)).catch(function () {}); },
    resolveChat: function () { return rpc('project:resolveChat', [].slice.call(arguments)); },
    appendChat: function () { return rpc('project:appendChat', [].slice.call(arguments)); },
    loadChat: function () { return rpc('project:loadChat', [].slice.call(arguments)); },
    rebindChat: function () { return rpc('project:rebindChat', [].slice.call(arguments)); },
    listChats: function () { return rpc('project:listChats', [].slice.call(arguments)); },
    deleteChat: function () { return rpc('project:deleteChat', [].slice.call(arguments)); },
    suggestFileName: function () { return rpc('ai:suggest-file-name', [].slice.call(arguments)); },
  };

  Object.defineProperty(window, "wordDesktop", { value: api, configurable: true });
  Object.defineProperty(window, "openDeskOfficeWordHostBridge", {
    value: {
      prepareDocxPath: function (p) { return rpc('word-host:prepare-open-path', [p, FP_TOKEN]); },
      notifyEditorVisible: function () {},
      notifyDocumentReady: function () {}
    },
    configurable: true
  });
  window.__fpWordDesktop = api;
  // Page diagnostics: the WebView2 host has no console hook on this SDK build,
  // so errors and rejections are forwarded over postMessage and logged.
  function fpLog(entry) {
    try { if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage({ __fpLog: entry }); } catch (e) {}
  }
  window.addEventListener('error', function (e) { fpLog({ kind: 'error', message: String(e.message), source: e.filename, line: e.lineno, col: e.colno, stack: e.error && e.error.stack }); });
  window.addEventListener('unhandledrejection', function (e) { fpLog({ kind: 'rejection', message: String(e.reason && (e.reason.message || e.reason)), stack: e.reason && e.reason.stack }); });
  // Hints for FileMeow's renderer: the office pages are served by this host and
  // the editor therefore runs in an iframe, not an Electron <webview>.
  window.__filemeowOfficeRoot = '/office';
  window.__filemeowHost = 'webview2';
})();
