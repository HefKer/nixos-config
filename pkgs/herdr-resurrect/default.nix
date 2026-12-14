{
  lib,
  stdenvNoCC,
  fetchFromGitHub,
  bash,
  fzf,
  jq,
  nodejs,
}:
stdenvNoCC.mkDerivation {
  pname = "herdr-resurrect";
  version = "0.2.0-unstable-2026-11-10";

  src = fetchFromGitHub {
    owner = "ntindle";
    repo = "herdr-resurrect";
    rev = "dab5bed632ccb28b480ae1bd601b4f60a41f66f1";
    hash = "sha256-KnCjJOQriC1d2FhP9Zx/m1aAinNNPSyHrm9+8959LKg=";
  };

  # herdr's PATH may have no node, fzf or jq. An agent pane is left to herdr's resume_agents_on_restore when agentResume is off, rather than relaunched fresh.
  postPatch = ''
    substituteInPlace herdr-plugin.toml \
      --replace-fail 'command = ["node", ' 'command = ["${lib.getExe nodejs}", ' \
      --replace-fail 'command = ["bash", ' 'command = ["${lib.getExe bash}", '
    substituteInPlace *-ui.sh \
      --replace-fail '"$(node ' '"$(${lib.getExe nodejs} '
    substituteInPlace open-space-ui.sh delete-space-ui.sh \
      --replace-fail 'command -v fzf ' 'command -v ${lib.getExe fzf} ' \
      --replace-fail '| fzf ' '| ${lib.getExe fzf} '
    substituteInPlace save-space.sh \
      --replace-fail 'command -v jq ' 'command -v ${lib.getExe jq} ' \
      --replace-fail '| jq ' '| ${lib.getExe jq} '
    substituteInPlace lib/restore.js --replace-fail \
      'if (resume) return resume;' 'if (resume || !require("./settings").load().agentResume) return resume;'
    # settings.json's labelCommands (by pane label) and programCommands (by program) override the relaunch; a store program's cmdline is a wrapper's unquoted args and a path GC can remove, so it relaunches by name.
    substituteInPlace lib/restore.js --replace-fail \
      '  if (pane.command && pane.command.restorable) {' \
      '  const relaunch = require("./settings").load();
      if (pane.label && (relaunch.labelCommands || {})[pane.label]) return relaunch.labelCommands[pane.label];
      if (pane.command && pane.command.restorable) {
        const name = allowlist.baseName((pane.command.argv || [])[0] || pane.command.name);
        if ((relaunch.programCommands || {})[name]) return relaunch.programCommands[name];
        if (String(pane.command.cmdline || "").startsWith("${builtins.storeDir}/")) return name;'
    # herdr keeps tab numbers and pane ids across a restart, so rehydrate finds a tab by its number alone and fills only the panes whose ids it still holds, splitting none: a snapshot older than the last tab or pane closed had a gone tab's panes relaunched in the next tab (one prompt pane given its relaunch twice), or a closed pane split back unlabelled.
    substituteInPlace lib/restore.js --replace-fail \
      'const liveTab = liveTabs.find((t) => t.number === tab.number) || liveTabs[ti];' \
      'const liveTab = liveTabs.find((t) => t.number === tab.number);' \
      --replace-fail \
      '    livePanes = orderLive(livePanes);' \
      '    livePanes = orderLive(livePanes);
        const byId = tab.panes.map((p) => livePanes.find((l) => l.pane_id === p.pane_id));
        if (byId.some(Boolean)) {
          tab.panes.forEach((p, i) => { if (byId[i]) fillPane(byId[i].pane_id, p, o, act); });
          return;
        }'
    # A program run with `exec` (the prompt pane's nvim) takes over the shell's pid, which upstream reads as an idle shell, so a relaunch was typed into the running nvim: the shell's pid counts as idle only while it still runs a shell.
    substituteInPlace lib/restore.js --replace-fail \
      'const real = pinfo.foreground_processes.filter((p) => p && p.pid !== pinfo.shell_pid);' \
      'const shell = /^-?(sh|bash|dash|zsh|fish|ksh|mksh|tcsh|csh|nu)$/;
      const real = pinfo.foreground_processes.filter((p) => p && (p.pid !== pinfo.shell_pid || !shell.test(p.name)));'
    # The startup hook restores each boot once a client attaches and agents resume; events only autosave, and not before that restore is done.
    substituteInPlace bin/on-event.js --replace-fail \
      "if (st === 'restoring') return;" "if (st !== 'done') return;"
    # An event inside the debounce left the snapshot as it was until a later one, which a closed tab or pane may never bring: one waiter per debounce saves once it ends, unless a save came first.
    substituteInPlace bin/on-event.js \
      --replace-fail 'function autosaveDebounced() {' 'async function autosaveDebounced() {' \
      --replace-fail \
      '  try { if (Date.now() - fs.statSync(LAST).mtimeMs < DEBOUNCE_MS) return; } catch { /* no last.json yet */ }' \
      '  try {
        const last = fs.statSync(LAST).mtimeMs;
        const wait = DEBOUNCE_MS - (Date.now() - last);
        if (wait > 0) {
          const pending = LAST + ".pending";
          try { fs.writeFileSync(pending, "", { flag: "wx" }); } catch {
            try { if (Date.now() - fs.statSync(pending).mtimeMs < 2 * DEBOUNCE_MS) return; } catch { return; }
            fs.writeFileSync(pending, "");
          }
          await new Promise((r) => setTimeout(r, wait));
          try { fs.unlinkSync(pending); } catch {}
          if (fs.statSync(LAST).mtimeMs !== last) return;
        }
      } catch { /* no last.json yet */ }'
    cat >>herdr-plugin.toml <<'EOF'

    [[startup]]
    command = ["${lib.getExe nodejs}", "bin/boot-restore.js"]
    EOF
    cp ${./boot-restore.js} bin/boot-restore.js
  '';

  dontBuild = true;

  installPhase = ''
    runHook preInstall
    mkdir $out
    cp -r herdr-plugin.toml package.json bin lib config *.sh $out/
    runHook postInstall
  '';

  meta = {
    description = "Herdr plugin that snapshots panes' programs and agents and relaunches them after a restart";
    homepage = "https://github.com/ntindle/herdr-resurrect";
    license = lib.licenses.mit;
  };
}
