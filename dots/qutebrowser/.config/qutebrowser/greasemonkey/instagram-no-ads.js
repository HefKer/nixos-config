// ==UserScript==
// @name         instagram-no-ads
// @namespace    https://github.com/hefker/dots
// @version      1.0.0
// @description  Drop Instagram's ads from its data before the page renders them: home feed, reels and stories.
// @match        *://www.instagram.com/*
// @run-at       document-start
// @grant        none
// @license      MIT
// ==/UserScript==

// Ads are served first-party, in the same GraphQL API as the posts, so the adblock's network
// rules can't reach them. Hiding a reel ad with CSS would leave its slide to scroll past, so they
// are taken out of the parsed JSON, which covers both the data embedded in the page and later
// requests. As of 2026-12-31 an ad is one of:
//   - a feed edge whose node has a non-null `ad` (xdt_api__v1__feed__timeline__connection)
//   - an entry of `ad_media_items` in xdt_injected_reels_units / xdt_injected_story_units

(function () {
  'use strict';

  // qutebrowser's `window` is a proxy; patch the real page's JSON
  const win = typeof unsafeWindow !== 'undefined' ? unsafeWindow : window;

  const isAdEdge = (edge) => !!(edge && edge.node && edge.node.ad);

  function prune(obj) {
    if (!obj || typeof obj !== 'object') return;
    if (Array.isArray(obj.ad_media_items)) obj.ad_media_items = [];
    if (Array.isArray(obj.edges) && obj.edges.some(isAdEdge)) {
      obj.edges = obj.edges.filter((edge) => !isAdEdge(edge));
    }
    for (const key in obj) prune(obj[key]);
  }

  win.JSON.parse = new Proxy(win.JSON.parse, {
    apply(target, thisArg, args) {
      const data = Reflect.apply(target, thisArg, args);
      const text = args[0];
      if (typeof text === 'string' &&
          (text.includes('ad_media_items') || text.includes('feed__timeline__connection'))) {
        try {
          prune(data);
        } catch (e) {
          console.error('instagram-no-ads:', e);
        }
      }
      return data;
    },
  });
})();
