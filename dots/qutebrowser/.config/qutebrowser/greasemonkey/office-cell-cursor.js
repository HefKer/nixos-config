// ==UserScript==
// @name         office-cell-cursor
// @namespace    https://github.com/hefker/dots
// @version      1.0.0
// @description  Show crosshair where Office pages ask for CSS cursor: cell, which this QtWebEngine draws as a yellow square.
// @match        *://*.sharepoint.com/*
// @match        *://*.officeapps.live.com/*
// @match        *://*.office.com/*
// @match        *://*.cloud.microsoft/*
// @run-at       document-start
// @grant        none
// @qute-js-world main
// @license      MIT
// ==/UserScript==

// QtWebEngine draws `cell` (with zoom-in/out, context-menu and vertical-text) from Chromium's
// bundled bitmap instead of the cursor theme (updateCursorFromResource in
// render_widget_host_view_qt.cpp), and here that bitmap comes out as a solid yellow square.
// Excel's grid asks for `cell`, so this swaps the keyword for `crosshair`, a theme cursor.
// Inline values are rewritten as the page sets them; a `cell` from a stylesheet, which may be
// cross-origin and unreadable, is overridden inline on the element under the pointer.

(function () {
  'use strict';

  // The fallback keyword ends the value: `cell` or `url(...) x y, cell`.
  const KEYWORD = /(^|,)(\s*)cell(\s*)$/i;
  const fix = (v) => (typeof v === 'string' ? v.replace(KEYWORD, '$1$2crosshair$3') : v);
  // A cursor declaration inside cssText or a style attribute.
  const fixDecls = (text) =>
    typeof text === 'string'
      ? text.replace(/(cursor\s*:)([^;!]*)/gi, (_, prop, value) => prop + fix(value.trimEnd()) + value.slice(value.trimEnd().length))
      : text;

  const decl = CSSStyleDeclaration.prototype;
  const patchAccessor = (proto, name, fixer) => {
    const d = Object.getOwnPropertyDescriptor(proto, name);
    if (!d || !d.set) return;
    Object.defineProperty(proto, name, {
      ...d,
      set(v) {
        d.set.call(this, fixer(v));
      },
    });
  };
  patchAccessor(decl, 'cursor', fix);
  patchAccessor(decl, 'cssText', fixDecls);

  const setProperty = decl.setProperty;
  decl.setProperty = function (name, value, priority) {
    if (String(name).toLowerCase() === 'cursor') value = fix(value);
    return setProperty.call(this, name, value, priority);
  };

  const setAttribute = Element.prototype.setAttribute;
  Element.prototype.setAttribute = function (name, value) {
    if (String(name).toLowerCase() === 'style') value = fixDecls(value);
    return setAttribute.call(this, name, value);
  };

  // Stylesheet-sourced `cell`: override inline on the hovered element, and drop the override
  // when the pointer comes back so a class change to e.g. col-resize still shows.
  const ours = new WeakSet();
  let pending = null;
  const check = () => {
    const el = pending;
    pending = null;
    if (!el || !el.style) return;
    if (ours.has(el)) {
      el.style.removeProperty('cursor');
      ours.delete(el);
    }
    // An inline value the page set through a setter is already fixed; one from the HTML is not.
    const inline = el.style.cursor;
    if (inline && !KEYWORD.test(inline)) return;
    const computed = getComputedStyle(el).cursor;
    if (KEYWORD.test(computed)) {
      setProperty.call(el.style, 'cursor', fix(computed));
      if (!inline) ours.add(el);
    }
  };
  document.addEventListener(
    'pointermove',
    (e) => {
      if (pending === null) requestAnimationFrame(check);
      pending = e.target;
    },
    { capture: true, passive: true },
  );
})();
