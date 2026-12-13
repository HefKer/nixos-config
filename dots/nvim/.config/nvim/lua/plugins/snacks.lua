return {
  "folke/snacks.nvim",
  -- Upstream bug (snacks 882c996): :bd clears the buffer's vars, so snacks
  -- forgets it attached its inline image manager, but keeps the manager's
  -- buffer-local autocmds. Reopening the file attaches a second manager, and
  -- both place the image: it's drawn twice (inline mode only, e.g. in herdr).
  -- Dropping the old manager's augroup on unload leaves one.
  init = function()
    vim.api.nvim_create_autocmd("BufUnload", {
      group = vim.api.nvim_create_augroup("snacks_image_inline_unload", { clear = true }),
      callback = function(ev)
        pcall(vim.api.nvim_del_augroup_by_name, "snacks.image.inline." .. ev.buf)
      end,
    })
  end,
  keys = {
    -- One note per project and filetype, across branches and worktrees (config.scratch)
    {
      "<leader>.",
      function()
        require("config.scratch").open()
      end,
      desc = "Toggle Scratch Buffer",
    },
    -- The issue this work belongs to, and the tracker's issues (open, all, by
    -- label or milestone), in place of LazyVim's lists of the git remote's
    -- repo (config.issue)
    {
      "<leader>gi",
      function()
        require("config.issue").open()
      end,
      desc = "GitHub Issue (this work)",
    },
    {
      "<leader>gI",
      function()
        require("config.issue").pick()
      end,
      desc = "GitHub Issues (open)",
    },
    {
      "<leader>gt",
      function()
        require("config.issue").by_label()
      end,
      desc = "GitHub Issues by Label",
    },
    {
      "<leader>ga",
      function()
        require("config.issue").all()
      end,
      desc = "GitHub Issues (all, closed too)",
    },
    {
      "<leader>gm",
      function()
        require("config.issue").by_milestone()
      end,
      desc = "GitHub Issues by Milestone",
    },
    -- Inline images are capped at 80 columns, and WezTerm blurs a screenshot
    -- shrunk that far. This opens the image file in a near-fullscreen float,
    -- where snacks renders it at the window's size.
    {
      "<leader>ci",
      function()
        Snacks.image.doc.at_cursor(function(src)
          if not src then
            return Snacks.notify.warn("No image under the cursor")
          end
          Snacks.win({ file = src, width = 0.9, height = 0.9, border = "rounded", keys = { q = "close" } })
        end)
      end,
      desc = "Image Under Cursor (Float)",
    },
    -- Yazi in nvim's :terminal gets no graphics protocol, so its previews are
    -- chafa's block art. This picker's preview is snacks.image: the real image.
    {
      "<leader>fP",
      function()
        local phone = vim.fs.normalize("~/Phone")
        Snacks.picker.files({
          cwd = vim.uv.fs_stat(phone) and phone or nil,
          ft = { "jpg", "jpeg", "png", "webp", "gif", "heic" },
          -- Newest first, the empty query included; a query still ranks by match first.
          transform = function(item)
            local path = Snacks.picker.util.path(item)
            local stat = path and vim.uv.fs_stat(path)
            item.mtime = stat and stat.mtime.sec or 0
          end,
          matcher = { sort_empty = true },
          sort = { fields = { "score:desc", "mtime:desc" } },
          -- Absolute paths of the selected images (Tab), else the current one,
          -- one per line on the clipboard: the files picker has no yank of its own.
          actions = {
            yank_paths = function(picker)
              local paths = vim.tbl_map(Snacks.picker.util.path, picker:selected({ fallback = true }))
              vim.fn.setreg("+", table.concat(paths, "\n"))
              Snacks.notify.info("Copied " .. #paths .. " path(s)")
            end,
          },
          win = {
            input = { keys = { ["<c-y>"] = { "yank_paths", mode = { "n", "i" } } } },
            list = { keys = { ["y"] = "yank_paths" } },
          },
        })
      end,
      desc = "Find Images (~/Phone, else cwd)",
    },
  },
  opts = {
    -- In an issue buffer, Enter or gf on a #n in the Blocked by, Blocking,
    -- Parent or Sub-issues rows opens that issue; elsewhere Enter keeps
    -- snacks' actions menu and gf its usual file jump (config.issue).
    gh = {
      keys = {
        select = {
          "<cr>",
          function(item)
            require("config.issue").follow(function(it)
              require("snacks.gh.actions").actions.gh_actions.action(it, { items = { it } })
            end)(item)
          end,
          desc = "Open Related Issue or Select Action",
        },
        issue_ref = {
          "gf",
          function(item)
            require("config.issue").follow(function()
              pcall(vim.cmd, "normal! gf")
            end)(item)
          end,
          desc = "Open Related Issue or File",
        },
      },
    },
    -- Renders markdown images inline and opens image files as images.
    image = {
      enabled = true,
      -- GitHub-hosted images (issue attachments in private repos included) come
      -- from a cache filled with `gh` auth (config.gh_image). Obsidian embeds an
      -- attachment by name alone (![[name.png]]), so also look in the vault's
      -- attachment folder; nil falls back to snacks' own lookup.
      resolve = function(file, src)
        local gh = require("config.gh_image").resolve(src)
        if gh then
          return gh
        end
        local dir = require("config.obsidian").attachment_dir(file)
        local path = dir and dir .. "/" .. src
        return path and vim.uv.fs_stat(path) and path or nil
      end,
    },
    picker = {
      hidden = true,
      ignored = true,

      exclude = {
        ".git",
        "node_modules",
        "dist",
        "build",
        ".venv",
      },

      sources = {
        -- A PR's diff opens full screen: long lines need the width, and
        -- maximize's <A-m> is taken by WezTerm.
        gh_diff = {
          layout = { fullscreen = true },
        },
        files = {
          hidden = true,
          ignored = true,
        },
        grep = {
          hidden = true,
          ignored = true,
        },
        explorer = {
          actions = {
            -- explorer_rename, prompting for the name only (config.rename)
            explorer_rename_name = function(picker, item)
              if not item then
                return
              end
              require("config.rename").rename(item.file, function(new, old)
                local Tree = require("snacks.explorer.tree")
                Tree:refresh(vim.fs.dirname(old))
                Tree:refresh(vim.fs.dirname(new))
                require("snacks.explorer.actions").update(picker, { target = new })
              end)
            end,
          },
          win = { list = { keys = { ["r"] = "explorer_rename_name" } } },
        },
      },
    },
  },
}
