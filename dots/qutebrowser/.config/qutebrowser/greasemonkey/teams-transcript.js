// ==UserScript==
// @name         teams-transcript
// @namespace    https://github.com/hefker/dots
// @version      1.1.0
// @description  Add a "Save transcript" button to a Teams meeting recap's transcript, even when its download is locked.
// @match        *://*.sharepoint.com/*/_layouts/15/xplatplugins.aspx*
// @run-at       document-idle
// @grant        none
// @license      MIT
// ==/UserScript==

// The recap's side panel is this SharePoint frame. Showing the transcript, it fetches the whole
// thing as JSON from .../media/transcripts/<id>/streamContent?format=json; the "no permission to
// download" lock only hides Teams' own button, not that endpoint. A recording with parts may load
// a part's transcript only from the encrypted .../cdnmedia/transcripts?transcriptkey=<id> instead,
// so the JSON URL is rebuilt from either request, read from the frame's resource timings.

(function () {
  'use strict';

  const ITEM = /\/drives\/([^/]+)\/items\/([^/?]+)\/(?:media\/transcripts\/([^/?]+)\/streamContent|cdnmedia\/transcripts\?)/;
  // The recording's own site: streamContent is under it, cdnmedia under the host root.
  const site = location.origin + location.pathname.split('/_layouts/')[0];
  let url = null;

  const transcriptUrl = (resource) => {
    const m = resource.match(ITEM);
    const id = m && (m[3] || new URL(resource).searchParams.get('transcriptkey'));
    return id && `${site}/_api/v2.1/drives/${m[1]}/items/${m[2]}/media/transcripts/${id}/streamContent?format=json`;
  };
  let button = null;

  const time = (offset) => offset.split('.')[0];

  // One heading per change of speaker, then that speaker's lines.
  const toText = (entries) => {
    const out = [];
    let last = null;
    for (const e of entries) {
      const speaker = e.speakerDisplayName || '?';
      if (speaker !== last) {
        out.push(`${out.length ? '\n' : ''}${speaker} ${time(e.startOffset)}`);
        last = speaker;
      }
      out.push(e.text);
    }
    return out.join('\n') + '\n';
  };

  // The recording's file name ("<meeting>-<date>-Meeting Recording.mp4") names the transcript file.
  const recordingName = async () => {
    try {
      const item = url.replace(/\/media\/transcripts\/.*/, '?$select=name');
      const r = await fetch(item, { credentials: 'include' });
      const name = (await r.json()).name;
      if (name) return name.replace(/\.[^.]+$/, '').replace(/Recording$/, 'Transcript');
    } catch (_) {}
    return 'transcript';
  };

  const save = async () => {
    button.disabled = true;
    button.textContent = 'Saving…';
    try {
      const r = await fetch(url, { credentials: 'include' });
      if (!r.ok) throw new Error(`HTTP ${r.status}`);
      const text = toText((await r.json()).entries);
      const a = document.createElement('a');
      a.href = URL.createObjectURL(new Blob([text], { type: 'text/plain' }));
      a.download = `${await recordingName()}.txt`;
      document.body.append(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(a.href), 60000);
      button.textContent = 'Save transcript';
    } catch (e) {
      button.textContent = `Failed: ${e.message}`;
    }
    button.disabled = false;
  };

  const show = () => {
    if (button) return;
    button = document.createElement('button');
    button.textContent = 'Save transcript';
    button.style.cssText =
      'position:fixed;left:12px;bottom:12px;z-index:2147483647;padding:6px 12px;' +
      'border:0;border-radius:4px;background:#5b5fc7;color:#fff;font:600 13px sans-serif;cursor:pointer';
    button.addEventListener('click', save);
    document.body.append(button);
  };

  new PerformanceObserver((list) => {
    for (const e of list.getEntries()) {
      const found = transcriptUrl(e.name);
      if (found) {
        url = found;
        show();
      }
    }
  }).observe({ type: 'resource', buffered: true });
})();
