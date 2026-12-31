// ==UserScript==
// @name         instagram-reel-comments
// @namespace    https://github.com/hefker/dots
// @version      1.0.0
// @description  Keep the comments open while scrolling Instagram's reels, and the first reel playing.
// @match        *://www.instagram.com/*
// @run-at       document-idle
// @grant        none
// @license      MIT
// ==/UserScript==

// Instagram closes the comments on every scroll, so they are opened again once the next reel has
// settled. Closing them by hand keeps them closed for that reel only.
// The comment button is found by its English label.

(function () {
  'use strict';

  const TICK_MS = 200;
  const RETRY_MS = 1500;
  const MAX_TRIES = 3;

  const START_MS = 10000;
  const INPUT_MS = 1000;

  let scroller = null;
  let startedAt = 0;
  let resumed = false;
  let lastInput = 0;
  let reel = null;
  let opened = false;
  let tries = 0;
  let lastTry = 0;

  function findScroller() {
    if (scroller && scroller.isConnected) return scroller;
    scroller = null;
    let el = document.querySelector('main video');
    while (el && !getComputedStyle(el).scrollSnapType.startsWith('y')) el = el.parentElement;
    if (el) {
      startedAt = Date.now();
      resumed = false;
    }
    return (scroller = el);
  }

  // null while between two reels
  function settledReel(box) {
    const top = box.getBoundingClientRect().top;
    for (const slide of box.children) {
      if (Math.abs(slide.getBoundingClientRect().top - top) < 2) return slide;
    }
    return null;
  }

  const commentButton = (slide) => {
    const icon = slide.querySelector('svg[aria-label="Comment"]');
    return icon && icon.closest('[role="button"]');
  };

  // The comments take the focus when they open, and then j/k, the arrows and PgDn no longer
  // reach the reels.
  function refocus(slide) {
    const el = document.activeElement;
    if (!el || !el.closest('[role="dialog"]') || el.matches('input, textarea, [contenteditable]')) return;
    const button = commentButton(slide);
    if (!button) return;
    button.style.outline = 'none';
    button.addEventListener('blur', () => { button.style.outline = ''; }, { once: true });
    button.focus({ preventScroll: true });
  }

  const commentsOpen = () => !!document.querySelector('[role="dialog"] svg[aria-label="Close"]');

  function tick() {
    if (document.hidden || !location.pathname.startsWith('/reels/')) return;
    const box = findScroller();
    const current = box && settledReel(box);
    if (!current) return;
    if (current !== reel) {
      reel = current;
      opened = false;
      tries = 0;
      lastTry = 0;
      return; // one tick for the previous reel's comments to close
    }
    if (opened) return;
    if (commentsOpen()) {
      opened = true;
      refocus(current);
      return;
    }
    // the click doesn't take while the page is still loading, or on a reel with comments off
    if (tries >= MAX_TRIES || Date.now() - lastTry < RETRY_MS) return;
    const button = commentButton(current);
    if (!button) return;
    tries++;
    lastTry = Date.now();
    button.click();
  }

  // Seconds after the first reel starts, Instagram inserts the next batch, takes the reel for
  // off-screen while the list shifts, pauses it and never resumes it. Undone once, and only when
  // no input could have meant the pause.
  function resumeFirst(event) {
    const video = event.target;
    if (resumed || Date.now() - startedAt > START_MS || Date.now() - lastInput < INPUT_MS) return;
    setTimeout(() => {
      if (resumed || !video.paused || video.ended || document.hidden || !document.hasFocus()) return;
      if (!location.pathname.startsWith('/reels/') || !scroller || !scroller.isConnected) return;
      const current = settledReel(scroller);
      if (!current || !current.contains(video)) return;
      resumed = true;
      video.play().catch(() => {});
    }, 300);
  }

  for (const type of ['pointerdown', 'keydown', 'wheel']) {
    document.addEventListener(type, () => { lastInput = Date.now(); }, { capture: true, passive: true });
  }
  document.addEventListener('pause', resumeFirst, true);
  setInterval(tick, TICK_MS);
})();
