// Injected into a page (or one of its frames) by background.js when ZeroTraceX asks.
// Indexing and acting follow the same rules as the CDP path: visible elements only,
// password fields are never touched, and a changed element is reported STALE, never clicked.

export function indexPage() {
  const sel = 'a,button,input,textarea,select,[role="button"],[role="link"],[role="textbox"],[contenteditable="true"]';
  const nodes = [...document.querySelectorAll(sel)].filter(el => {
    const r = el.getBoundingClientRect();
    const st = getComputedStyle(el);
    return r.width > 4 && r.height > 4 && st.visibility !== 'hidden' && st.display !== 'none' && !el.disabled;
  }).slice(0, 80);
  window.__ztNodes = nodes;
  window.__ztMeta = nodes.map(el => ({
    tag: el.tagName.toLowerCase(),
    label: (el.innerText || el.getAttribute('aria-label') || el.getAttribute('placeholder') || el.getAttribute('name') || el.getAttribute('title') || '').replace(/\s+/g, ' ').trim().slice(0, 60)
  }));
  return {
    url: location.href,
    title: document.title,
    items: nodes.map((el, idx) => {
      const tag = el.tagName.toLowerCase();
      const type = (el.getAttribute('type') || '').toLowerCase();
      const pw = tag === 'input' && type === 'password';
      return { idx, tag, type, pw, label: pw ? '[password field]' : window.__ztMeta[idx].label };
    })
  };
}

export function actPage(index, op, text, submit) {
  const el = (window.__ztNodes || [])[index];
  const m = (window.__ztMeta || [])[index];
  if (!el || !el.isConnected) return 'MISSING';
  const curLbl = (el.innerText || el.getAttribute('aria-label') || el.getAttribute('placeholder') || el.getAttribute('name') || el.getAttribute('title') || '').replace(/\s+/g, ' ').trim().slice(0, 60);
  if (m && (el.tagName.toLowerCase() !== m.tag || (m.label && curLbl !== m.label))) return 'STALE';
  if (el.tagName === 'INPUT' && (el.type || '').toLowerCase() === 'password') return 'PASSWORD';
  el.scrollIntoView({ block: 'center' });
  if (op === 'click') { el.click(); return 'OK:' + (curLbl || el.tagName).slice(0, 60); }
  el.focus();
  if (el.isContentEditable) {
    el.innerText = text;
  } else {
    const proto = el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
    const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
    if (setter) setter.call(el, text); else el.value = text;
  }
  el.dispatchEvent(new Event('input', { bubbles: true }));
  el.dispatchEvent(new Event('change', { bubbles: true }));
  if (submit) {
    el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true }));
    el.dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true }));
    if (el.form && typeof el.form.requestSubmit === 'function') el.form.requestSubmit();
  }
  return 'OK:' + (curLbl || el.tagName).slice(0, 60);
}
