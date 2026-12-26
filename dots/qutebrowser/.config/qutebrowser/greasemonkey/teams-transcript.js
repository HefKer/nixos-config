// ==UserScript==
// @name         teams-transcript
// @namespace    https://github.com/hefker/dots
// @version      1.2.0
// @description  Add "Save transcript" to a Teams recap's transcript and "Save all transcripts" to its player, even when the download is locked.
// @match        *://*.sharepoint.com/*/_layouts/15/xplatplugins.aspx*
// @match        *://*.sharepoint.com/*/_layouts/15/streamembed.aspx*
// @match        https://teams.cloud.microsoft/*
// @match        https://teams.microsoft.com/*
// @run-at       document-idle
// @grant        none
// @license      MIT
// ==/UserScript==

// The recap's side panel is this SharePoint frame. Showing the transcript, it fetches the whole
// thing as JSON from .../media/transcripts/<id>/streamContent?format=json; the "no permission to
// download" lock only hides Teams' own button, not that endpoint. A recording with parts may load
// a part's transcript only from the encrypted .../cdnmedia/transcripts?transcriptkey=<id> instead,
// so the JSON URL is rebuilt from either request, read from the frame's resource timings.
//
// "Save all transcripts" sits in the recap's player, another SharePoint frame. Only the Teams page
// can read the chat's messages, which it caches in IndexedDB, and only the SharePoint frame can
// fetch transcripts, so the frame asks the page for the chat's recordings by postMessage.

(function () {
  'use strict';

  const TEAMS = ['https://teams.cloud.microsoft', 'https://teams.microsoft.com'];
  const ASK = 'teams-transcript:ask';
  const ANSWER = 'teams-transcript:answer';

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

  const download = (blob, name) => {
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = name;
    document.body.append(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(a.href), 60000);
  };

  const transcriptName = (recording) => recording.replace(/\.[^.]+$/, '').replace(/Recording$/, 'Transcript');

  const getJson = async (url) => {
    const r = await fetch(url, { credentials: 'include', headers: { Accept: 'application/json' } });
    if (!r.ok) throw new Error(`HTTP ${r.status}`);
    return r.json();
  };

  const addButton = (label, place, onClick) => {
    const button = document.createElement('button');
    button.textContent = label;
    button.style.cssText =
      `position:fixed;${place};z-index:2147483647;padding:6px 12px;` +
      'border:0;border-radius:4px;background:#5b5fc7;color:#fff;font:600 13px sans-serif;cursor:pointer';
    button.addEventListener('click', onClick);
    document.body.append(button);
    return button;
  };

  const transcriptPanel = () => {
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

    // The recording's file name ("<meeting>-<date>-Meeting Recording.mp4") names the transcript file.
    const recordingName = async () => {
      try {
        const item = url.replace(/\/media\/transcripts\/.*/, '?$select=name');
        const { name } = await getJson(item);
        if (name) return transcriptName(name);
      } catch (_) {}
      return 'transcript';
    };

    const save = async () => {
      button.disabled = true;
      button.textContent = 'Saving…';
      try {
        const { entries } = await getJson(url);
        download(new Blob([toText(entries)], { type: 'text/plain' }), `${await recordingName()}.txt`);
        button.textContent = 'Save transcript';
      } catch (e) {
        button.textContent = `Failed: ${e.message}`;
      }
      button.disabled = false;
    };

    new PerformanceObserver((list) => {
      for (const e of list.getEntries()) {
        const found = transcriptUrl(e.name);
        if (found) {
          url = found;
          button ??= addButton('Save transcript', 'left:12px;bottom:12px', save);
        }
      }
    }).observe({ type: 'resource', buffered: true });
  };

  const crc32 = (bytes) => {
    let crc = ~0;
    for (const byte of bytes) {
      crc ^= byte;
      for (let k = 0; k < 8; k++) crc = (crc >>> 1) ^ (crc & 1 ? 0xedb88320 : 0);
    }
    return ~crc >>> 0;
  };

  // An uncompressed zip of a Map of file name to text: qutebrowser asks where to save each
  // download, so many files go in one.
  const zip = (files) => {
    const u16 = (n) => [n & 255, (n >>> 8) & 255];
    const u32 = (n) => [...u16(n), ...u16(n >>> 16)];
    const now = new Date();
    const dosTime = (now.getHours() << 11) | (now.getMinutes() << 5) | (now.getSeconds() >> 1);
    const dosDate = ((now.getFullYear() - 1980) << 9) | ((now.getMonth() + 1) << 5) | now.getDate();
    const body = [];
    const directory = [];
    let offset = 0;
    let directorySize = 0;
    for (const [name, text] of files) {
      const path = new TextEncoder().encode(name);
      const data = new TextEncoder().encode(text);
      // Version 2.0, UTF-8 names, stored; then time, CRC, both sizes, name length, no extra field.
      const common = [
        ...u16(20), ...u16(0x800), ...u16(0), ...u16(dosTime), ...u16(dosDate),
        ...u32(crc32(data)), ...u32(data.length), ...u32(data.length), ...u16(path.length), ...u16(0),
      ];
      const local = new Uint8Array([...u32(0x04034b50), ...common, ...path]);
      const central = new Uint8Array([
        ...u32(0x02014b50), ...u16(20), ...common, ...u16(0), ...u16(0), ...u16(0), ...u32(0), ...u32(offset), ...path,
      ]);
      body.push(local, data);
      directory.push(central);
      offset += local.length + data.length;
      directorySize += central.length;
    }
    const end = new Uint8Array([
      ...u32(0x06054b50), ...u16(0), ...u16(0), ...u16(files.size), ...u16(files.size),
      ...u32(directorySize), ...u32(offset), ...u16(0),
    ]);
    return new Blob([...body, ...directory, end], { type: 'application/zip' });
  };

  const player = () => {
    const params = new URLSearchParams(location.search);
    const fileId = [...params].find(([key]) => key.toLowerCase() === 'uniqueid')?.[1];
    const teams = location.ancestorOrigins[0];
    if (!fileId || !TEAMS.includes(teams)) return;

    const askRecordings = () =>
      new Promise((resolve, reject) => {
        const done = (settle, value) => {
          clearTimeout(timer);
          removeEventListener('message', onMessage);
          settle(value);
        };
        const onMessage = (e) => {
          if (e.origin !== teams || e.data?.type !== ANSWER) return;
          if (e.data.error) done(reject, new Error(e.data.error));
          else done(resolve, e.data.recordings);
        };
        const timer = setTimeout(() => done(reject, new Error('no answer from Teams')), 20000);
        addEventListener('message', onMessage);
        parent.postMessage({ type: ASK, fileId }, teams);
      });

    const addFile = (files, name, text) => {
      let path = `${name}.txt`;
      for (let n = 2; files.has(path); n++) path = `${name} ${n}.txt`;
      files.set(path, text);
    };

    // Resolves to why nothing was added to files, or null.
    const addTranscripts = async (files, { name, site, drive, item }) => {
      if (new URL(site).origin !== location.origin) return 'on another SharePoint site';
      const base = `${site}/_api/v2.1/drives/${drive}/items/${item}/media/transcripts`;
      try {
        const transcripts = (await getJson(base)).value;
        if (!transcripts.length) return 'no transcript';
        for (const { id } of transcripts) {
          const { entries } = await getJson(`${base}/${id}/streamContent?format=json`);
          addFile(files, transcriptName(name), toText(entries));
        }
        return null;
      } catch (e) {
        return e.message === 'HTTP 404' ? 'recording deleted' : e.message;
      }
    };

    const button = addButton('Save all transcripts', 'left:12px;top:12px', async () => {
      button.disabled = true;
      button.title = '';
      button.textContent = 'Finding recordings…';
      try {
        const recordings = await askRecordings();
        const files = new Map();
        const skipped = [];
        for (const [i, recording] of recordings.entries()) {
          button.textContent = `Fetching ${i + 1}/${recordings.length}…`;
          const why = await addTranscripts(files, recording);
          if (why) skipped.push(`${recording.name}: ${why}`);
        }
        const chat = recordings[0].name.replace(/-\d{8}_.*|\.[^.]+$/, '');
        if (files.size) download(zip(files), `${chat} transcripts.zip`);
        button.textContent = `Saved ${recordings.length - skipped.length}, skipped ${skipped.length}`;
        button.title = skipped.join('\n');
      } catch (e) {
        button.textContent = `Failed: ${e.message}`;
      }
      button.disabled = false;
    });
    // Out of the video's way unless the mouse is over it.
    const style = document.createElement('style');
    button.id = 'teams-transcript-all';
    style.textContent = ':root:not(:hover) #teams-transcript-all:enabled { opacity: 0 }';
    document.head.append(style);
  };

  const teamsPage = () => {
    // A drive item's ID ends in its file's GUID: 128 bits in base32, the first three fields
    // little-endian. The player's URL has only the GUID.
    const itemGuid = (item) => {
      let n = 0n;
      for (const c of item.slice(-26)) n = n * 32n + BigInt('ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'.indexOf(c));
      const b = BigInt.asUintN(128, n).toString(16).padStart(32, '0').match(/../g);
      const field = (from, to) => b.slice(from, to).reverse().join('');
      return [field(0, 4), field(4, 6), field(6, 8), b.slice(8, 10).join(''), b.slice(10).join('')].join('-');
    };

    const result = (request) =>
      new Promise((resolve, reject) => {
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
      });

    const ENTITIES = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'" };

    // By regex, since the page's Trusted Types policy refuses DOMParser.
    const attribute = (tag, name) =>
      tag?.match(new RegExp(`\\s${name}="([^"]*)"`))?.[1]
        .replace(/&(?:#x([\da-f]+)|#(\d+)|(amp|lt|gt|quot|apos));/gi, (_, hex, dec, named) =>
          named ? ENTITIES[named.toLowerCase()] : String.fromCodePoint(hex ? parseInt(hex, 16) : dec));

    const parseRecording = (content) => {
      const tag = (pattern) => content.match(pattern)?.[0];
      if (attribute(tag(/<RecordingStatus\s[^>]*>/), 'status') !== 'Success') return null;
      const video = tag(/<item\s[^>]*type="onedriveForBusinessVideo"[^>]*>/);
      const site = attribute(video, 'uri')?.match(/^(https:\/\/[^/]+\.sharepoint\.com)\/:v:\/\w\/((?:personal|sites|teams)\/[^/]+)\//);
      const drive = attribute(video, 'driveId');
      const item = attribute(video, 'driveItemId');
      if (!site || !drive || !item) return null;
      const name = attribute(tag(/<OriginalName\s[^>]*>/), 'v') || 'recording';
      return { name, site: `${site[1]}/${site[2]}`, drive, item };
    };

    // Every signed-in account has its own database, so all are searched for the player's recording.
    const recordingsWith = async (fileId) => {
      for (const { name } of await indexedDB.databases()) {
        if (!name.startsWith('Teams:replychain-manager:')) continue;
        const db = await result(indexedDB.open(name));
        const chats = new Map();
        try {
          for (const store of db.objectStoreNames) {
            for (const row of await result(db.transaction(store).objectStore(store).getAll())) {
              for (const message of Object.values(row.messageMap || {})) {
                if (message.messageType !== 'RichText/Media_CallRecording') continue;
                const recording = parseRecording(message.content || '');
                if (!recording) continue;
                if (!chats.has(row.conversationId)) chats.set(row.conversationId, new Map());
                chats.get(row.conversationId).set(recording.item, recording);
              }
            }
          }
        } finally {
          db.close();
        }
        for (const chat of chats.values()) {
          const recordings = [...chat.values()];
          if (recordings.some(({ item }) => itemGuid(item) === fileId.toLowerCase())) {
            return recordings.sort((a, b) => a.name.localeCompare(b.name));
          }
        }
      }
      throw new Error("recording not in Teams' cached messages");
    };

    addEventListener('message', async (e) => {
      if (e.data?.type !== ASK || !/^https:\/\/[^/]+\.sharepoint\.com$/.test(e.origin)) return;
      const answer = { type: ANSWER };
      try {
        answer.recordings = await recordingsWith(String(e.data.fileId));
      } catch (error) {
        answer.error = error.message;
      }
      e.source.postMessage(answer, e.origin);
    });
  };

  if (TEAMS.includes(location.origin)) teamsPage();
  else if (location.pathname.endsWith('/streamembed.aspx')) player();
  else transcriptPanel();
})();
