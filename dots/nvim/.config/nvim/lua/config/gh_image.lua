-- Images hosted on GitHub, fetched with the user's `gh` auth so private-repo
-- ones (HefKer/backlog-attachments) render too: snacks' own curl gets a 404
-- for them. Each image is fetched once into a disk cache keyed by URL, so
-- reopening an issue reads the file. Other URLs are left to snacks.
local M = {}

M.dir = vim.fn.stdpath("cache") .. "/gh-images"

local pending = {} ---@type table<string, true> fetches in flight
local failed = {} ---@type table<string, true> fetches that failed this session

---@param url string
local function strip_query(url)
  return (url:gsub("[?#].*$", ""))
end

-- snacks URL-decodes the src before resolving, so the path is encoded again
local function enc(s)
  return (s:gsub("[^%w%-%._~/]", function(c)
    return ("%%%02X"):format(c:byte())
  end))
end

--- The `gh api` contents path for a GitHub file URL, or nil for any other URL.
--- Takes github.com/<o>/<r>/blob|raw/<ref>/<path> and
--- raw.githubusercontent.com/<o>/<r>/<ref>/<path>; <ref> is one path segment.
---@param url string
---@return string?
function M.api_path(url)
  url = strip_query(url)
  local owner, repo, kind, ref, path = url:match("^https?://github%.com/([^/]+)/([^/]+)/(%l+)/([^/]+)/(.+)$")
  if kind ~= "blob" and kind ~= "raw" then
    owner, repo, ref, path = url:match("^https?://raw%.githubusercontent%.com/([^/]+)/([^/]+)/([^/]+)/(.+)$")
  end
  if not owner then
    return nil
  end
  return ("repos/%s/%s/contents/%s?ref=%s"):format(owner, repo, enc(path), enc(ref))
end

--- Redraws images in every buffer snacks attached to, so a fetched image
--- replaces its placeholder: inline mode re-runs on WinScrolled, float mode
--- on CursorMoved. Only the group of the mode in use exists, so the other
--- call fails quietly.
local function redraw()
  for _, buf in ipairs(vim.api.nvim_list_bufs()) do
    if vim.b[buf].snacks_image_attached then
      pcall(vim.api.nvim_exec_autocmds, "WinScrolled", { group = "snacks.image.inline." .. buf, buffer = buf })
      if buf == vim.api.nvim_get_current_buf() then
        pcall(vim.api.nvim_exec_autocmds, "CursorMoved", { group = "snacks.image.doc." .. buf, buffer = buf })
      end
    end
  end
end

---@param url string
---@param api string
---@param file string
local function fetch(url, api, file)
  pending[url] = true
  local ok, err = pcall(vim.system, { "gh", "api", "-H", "Accept: application/vnd.github.raw", api }, {}, function(out)
    vim.schedule(function()
      pending[url] = nil
      if out.code == 0 and out.stdout and #out.stdout > 0 then
        vim.fn.mkdir(M.dir, "p")
        local tmp = file .. ".part"
        local fd = io.open(tmp, "wb")
        if fd then
          fd:write(out.stdout)
          fd:close()
          if vim.uv.fs_rename(tmp, file) then
            return redraw()
          end
        end
      end
      failed[url] = true
      vim.notify(("Image fetch failed: %s\n%s"):format(url, vim.trim(out.stderr or "")), vim.log.levels.WARN)
    end)
  end)
  if not ok then -- gh missing from PATH
    pending[url] = nil
    failed[url] = true
    vim.notify(("Image fetch failed: %s\n%s"):format(url, err), vim.log.levels.WARN)
  end
end

--- Whether the current buffer is a snacks.gh edit box (a comment, an issue
--- body). snacks.gh writes it as a scratch file whose `.meta` holds no repo,
--- only a title such as "Comment on issue #368".
---@return boolean
function M.is_edit_buf()
  local file = vim.api.nvim_buf_get_name(0)
  if vim.fs.dirname(file) ~= vim.fn.stdpath("data") .. "/scratch" then
    return false
  end
  local ok, meta = pcall(function()
    return vim.json.decode(table.concat(vim.fn.readfile(file .. ".meta"), "\n"))
  end)
  return ok and type(meta.name) == "string" and meta.name:match("#%d+$") ~= nil
end

--- img-clip's template for a snacks.gh edit box: uploads the saved image with
--- `backlog upload` (the private attachments repo) and embeds its URL, so the
--- comment carries an image GitHub can show. The local copy is removed either
--- way. A failed upload returns "", which inserts nothing: nil would make
--- img-clip fall back to markdown's template and embed the deleted local path.
---@param args { file_path: string }
---@return string
function M.upload_template(args)
  vim.notify("Uploading image…")
  local out = vim.system({ "backlog", "upload", args.file_path }, { text = true }):wait(60000)
  os.remove(args.file_path)
  local url = vim.trim(out.stdout or "")
  if out.code ~= 0 or url == "" then
    vim.notify("Image upload failed\n" .. vim.trim(out.stderr or ""), vim.log.levels.ERROR)
    return ""
  end
  return ("![image](%s)"):format(url)
end

--- The local file for a GitHub-hosted image, for snacks' `image.resolve`. Nil
--- for other URLs. Until the fetch lands, and after it fails, returns a path
--- that never exists, which snacks shows as nothing: the markdown line stays.
---@param src string
---@return string?
function M.resolve(src)
  local api = M.api_path(src)
  if not api then
    return nil
  end
  local key = vim.fn.sha256(src):sub(1, 16)
  local ext = strip_query(src):match("%.(%w+)$")
  local file = ("%s/%s.%s"):format(M.dir, key, ext and ext:lower() or "png")
  if vim.uv.fs_stat(file) then
    return file
  end
  if not pending[src] and not failed[src] then
    fetch(src, api, file)
  end
  -- a distinct path, since snacks caches an image by path, failures included
  return ("%s/%s.missing.png"):format(M.dir, key)
end

return M
