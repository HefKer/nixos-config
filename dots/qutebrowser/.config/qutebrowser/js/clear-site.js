// :clear-site. HttpOnly cookies are out of a script's reach, so a login kept in one survives.
// The value it returns is the message :jseval shows. The asynchronous parts finish after
// that, and console messages from :jseval never reach the UI, so their failures alert.
(() => {
  const site = location.hostname || location.origin;
  if (location.origin === "null") return `clear-site: ${location.protocol} pages have no storage of their own`;
  if (!confirm(`Clear storage for ${site}?`)) return "clear-site: nothing cleared";

  const failure = (what, e) => `${what} (${e?.message ?? e})`;
  const failedNow = [];
  const attempt = (what, fn) => {
    try {
      fn();
    } catch (e) {
      failedNow.push(failure(what, e));
    }
  };
  const cookieNames = () =>
    document.cookie
      .split(";")
      .map((pair) => pair.split("=")[0].trim())
      .filter(Boolean);

  attempt("localStorage", () => localStorage.clear());
  attempt("sessionStorage", () => sessionStorage.clear());
  attempt("cookies", () => {
    // A cookie is removed only by one with its name, domain and path, which script
    // can't read: expire it under every domain and path this page could have set it with.
    const labels = location.hostname.split(".");
    const domains = [""].concat(labels.slice(0, -1).map((_, i) => `; domain=.${labels.slice(i).join(".")}`));
    const parts = location.pathname.split("/");
    const paths = parts.map((_, i) => `; path=${parts.slice(0, i + 1).join("/") || "/"}`);
    const secure = location.protocol === "https:" ? "; Secure" : "";
    for (const name of cookieNames()) {
      for (const domain of domains) {
        for (const path of paths) {
          document.cookie = `${name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT${domain}${path}${secure}`;
        }
      }
    }
    if (document.cookie) throw new Error(`left: ${cookieNames().join(", ")}`);
  });

  // A deletion the page's own open connection blocks finishes once the reload closes it.
  const deleteDb = (name) =>
    new Promise((resolve, reject) => {
      const request = indexedDB.deleteDatabase(name);
      request.onsuccess = request.onblocked = resolve;
      request.onerror = () => reject(request.error);
    });
  const later = [
    ["IndexedDB", async () => Promise.all((await indexedDB.databases()).map((db) => deleteDb(db.name)))],
    ["Cache Storage", async () => window.caches && Promise.all((await caches.keys()).map((key) => caches.delete(key)))],
    [
      "service workers",
      async () =>
        navigator.serviceWorker &&
        Promise.all((await navigator.serviceWorker.getRegistrations()).map((r) => r.unregister())),
    ],
  ];
  const failedLater = [];
  Promise.all(later.map(([what, fn]) => fn().catch((e) => failedLater.push(failure(what, e))))).then(() => {
    if (failedLater.length) alert(`clear-site: couldn't clear ${failedLater.join(", ")} for ${site}`);
    location.reload();
  });

  const note = "HttpOnly cookies are not touched";
  return failedNow.length
    ? `clear-site: couldn't clear ${failedNow.join(", ")} for ${site}; clearing the rest and reloading. ${note}`
    : `clear-site: cleared web storage and script cookies for ${site}; clearing IndexedDB, caches and service workers, then reloading. ${note}`;
})();
