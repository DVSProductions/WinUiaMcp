// Shared by every page of the fixture: options, the log (through the host), host requests, --busy,
// --churn-ms, and small DOM helpers. Plain script, no modules: each page loads it first.
'use strict';

const Fx = (() => {
  const params = new URLSearchParams(location.search);
  const handlers = {};
  const webview = window.chrome && window.chrome.webview;

  if (webview) {
    webview.addEventListener('message', ev => {
      const m = ev.data;
      if (m && handlers[m.t]) handlers[m.t](m);
    });
  }

  const pad = (n, w = 2) => String(n).padStart(w, '0');

  const Fx = {
    params,
    key: params.get('key') || 'webview2',
    int(name, def) {
      const v = params.get(name);
      return v === null || v === '' ? def : parseInt(v, 10);
    },
    send(message) {
      if (webview) webview.postMessage(message);
    },
    /** One line in the app's log ("<ms> <event>"), written by the host. */
    log(evt) {
      Fx.send({ t: 'log', e: evt });
    },
    changed(id, value) {
      Fx.log('changed ' + id + '=' + value);
    },
    /** A message from the host ("status", "message-box-result", ...). */
    on(type, handler) {
      handlers[type] = handler;
    },
    /** Tells the host the page is built (the main window logs "shown" then). */
    ready() {
      Fx.send({ t: 'ready' });
    },
    pad,
    /** yyyy-MM-dd HH:mm:ss, the log's culture-invariant form. */
    fmt(d) {
      return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate()) + ' ' +
        pad(d.getHours()) + ':' + pad(d.getMinutes()) + ':' + pad(d.getSeconds());
    },
    /** The value of an <input type=datetime-local step=1>: yyyy-MM-ddTHH:mm:ss. */
    localValue(d) {
      return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate()) + 'T' +
        pad(d.getHours()) + ':' + pad(d.getMinutes()) + ':' + pad(d.getSeconds());
    },
    /** Parses a datetime-local, date or time input's value (missing parts from base). */
    parseLocal(value, base) {
      const b = base || new Date(2026, 5, 15, 8, 30, 0);
      let m = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})(?::(\d{2}))?/.exec(value);
      if (m) return new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +(m[6] || 0));
      m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
      if (m) return new Date(+m[1], +m[2] - 1, +m[3], b.getHours(), b.getMinutes(), b.getSeconds());
      m = /^(\d{2}):(\d{2})(?::(\d{2}))?$/.exec(value);
      if (m) return new Date(b.getFullYear(), b.getMonth(), b.getDate(), +m[1], +m[2], +(m[3] || 0));
      return null;
    },
    /** document.createElement with attributes, properties and children. */
    el(tag, attrs, ...children) {
      const e = document.createElement(tag);
      for (const [k, v] of Object.entries(attrs || {})) {
        if (v === null || v === undefined || v === false) continue;
        if (k === 'text') e.textContent = v;
        else if (k === 'value' || k === 'checked' || k === 'selected' || k === 'indeterminate') e[k] = v;
        else if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
        else e.setAttribute(k, v === true ? '' : v);
      }
      for (const c of children.flat()) {
        if (c === null || c === undefined) continue;
        e.append(c instanceof Node ? c : document.createTextNode(String(c)));
      }
      return e;
    },
    /** Asks the host for a system message box; resolves with its button ("Yes", "No", "OK"). */
    messageBox(text, title, buttons) {
      const id = String(Math.random()).slice(2);
      return new Promise(resolve => {
        const prev = handlers['message-box-result'];
        handlers['message-box-result'] = m => {
          if (m.id !== id) { if (prev) prev(m); return; }
          handlers['message-box-result'] = prev;
          resolve(m.result);
        };
        Fx.send({ t: 'message-box', text, title, buttons, id });
      });
    },
    /** --busy W/P: the page's main thread works W ms every P ms (the host's UI thread does the same). */
    startBusy() {
      const busy = params.get('busy');
      if (!busy) return;
      const [w, p] = busy.split('/').map(Number);
      if (!(w > 0 && p > 0)) return;
      setInterval(() => {
        const end = performance.now() + w;
        while (performance.now() < end) { /* busy */ }
      }, p);
    },
    /** The fault controls a page shows below its content: only --churn-ms applies to a web page. */
    faultControls(parent) {
      const ms = Fx.int('churn', 0);
      if (!(ms > 0)) return;
      const panel = Fx.el('div', { id: 'churnPanel', role: 'group', 'aria-label': 'Churn panel', class: 'churn' });
      parent.append(panel);
      let n = 0;
      setInterval(() => {
        n++;
        panel.append(Fx.el('span', { id: 'churn' + n, class: 'churn-label', text: 'Churn ' + n }));
        while (panel.children.length > 30) panel.firstElementChild.remove();
      }, ms);
    },
  };
  Fx.startBusy();
  return Fx;
})();
