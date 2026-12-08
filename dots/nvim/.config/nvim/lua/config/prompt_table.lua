-- Pipe tables in the prompt pane's reply viewer, redrawn as plain-text box grids whose
-- cells wrap to fit the window. render-markdown pads each row to its widest cell, so
-- a table wider than the window breaks mid-row under soft wrap, and its own cell
-- wrapping shows the cursor row as raw markdown. Markers are stripped rather than
-- concealed, since nvim wraps on the raw width, and code spans, header and borders
-- are coloured with extmarks instead. A link shows its text, coloured as a link, and its
-- extmark carries the target, which gx opens.
--
-- Rows drawn into a markdown buffer (the viewer) are still parsed as markdown, so the
-- inline parser would pair a stray _ or * across rows and conceal it, shifting the
-- borders. With `escape`, each such marker is drawn backslash-escaped: the parser
-- conceals only the backslash, always, and the grid is narrowed until its raw width,
-- which is what nvim wraps on, still fits.
local M = {}

local dw = vim.fn.strdisplaywidth

-- ASCII punctuation the inline parser can conceal or pair: escapes, emphasis,
-- strikethrough, links, images, autolinks and HTML, entities, latex.
local marker = "[\\`*_%[%]<>&!~$]"
local function escape(text)
  return (text:gsub(marker, "\\%0"))
end

local function link_at(rest)
  return rest:match("^%[([^%]]*)%](%b())")
end

local function autolink_at(rest)
  return rest:match("^<(%a[%w+.-]*:[^%s<>]+)>")
end

-- A bare http(s) address starting at byte i, trailing sentence punctuation dropped.
local function bare_url_at(text, i)
  if text:sub(i - 1, i - 1):match("[%w/]") then
    return nil
  end
  local addr = text:sub(i):match("^https?://%S+")
  if not addr then
    return nil
  end
  addr = addr:gsub("[.,;:!?*]+$", "")
  if addr:sub(-1) == ")" and not addr:find("(", 1, true) then
    addr = addr:sub(1, -2)
  end
  return addr
end

-- Cell text -> segments { text, code, bold, url, bare }, cut at ` and ** (not inside code)
-- and at links: [text](target) keeps its text, <scheme:...> and bare http(s) URLs
-- their address (bare), each with the target as url.
local function segments(text)
  local out, cur, code, bold, i = {}, "", false, false, 1
  local url, close -- the link being read, and the byte of its text's ]
  local function flush()
    if cur ~= "" then
      table.insert(out, { text = cur, code = code, bold = bold, url = url })
    end
    cur = ""
  end
  while i <= #text do
    local c = text:sub(i, i)
    local rest = text:sub(i)
    local auto, bare = autolink_at(rest), bare_url_at(text, i)
    if i == close then
      flush()
      local _, e = text:find("^%b()", i + 1)
      i, url, close = e, nil, nil
    elseif c == "`" then
      flush()
      code = not code
    elseif not code and text:sub(i, i + 1) == "**" then
      flush()
      bold = not bold
      i = i + 1
    elseif not code and not url and (link_at(rest) or rest:match("^!%[") and link_at(rest:sub(2))) then
      flush()
      -- an image shows as a link to its source, without the !
      if c == "!" then
        i, rest = i + 1, rest:sub(2)
      end
      local label, target = link_at(rest)
      -- the destination, without a title or the <> around one with spaces
      target = vim.trim(target:sub(2, -2))
      url, close = target:match("^<([^>]*)>") or target:match("^%S*"), i + #label + 1
    elseif not code and not url and (auto or bare) then
      flush()
      local addr = auto or bare
      table.insert(out, { text = addr, code = false, bold = bold, url = addr, bare = true })
      -- onto the address's last byte, or an autolink's >
      i = i + #addr + (auto and 1 or -1)
    else
      cur = cur .. c
    end
    i = i + 1
  end
  flush()
  return out
end

-- Segments -> units, each the run of segments between whitespace, so `config.kdl`;
-- wraps as one word with no space before the ;
local function units(text)
  local out, glue = {}, false
  for _, seg in ipairs(segments(text)) do
    local first = true
    for lead, word in seg.text:gmatch("(%s*)(%S+)") do
      local piece = vim.tbl_extend("force", seg, { text = word })
      if first and lead == "" and glue and #out > 0 then
        table.insert(out[#out], piece)
      else
        table.insert(out, { piece })
      end
      first = false
    end
    glue = not seg.text:match("%s$")
  end
  return out
end

local function unit_width(unit)
  local n = 0
  for _, piece in ipairs(unit) do
    n = n + dw(piece.text)
  end
  return n
end

-- A unit wider than the column, cut into column-wide units.
local function cut(unit, w)
  local out, cur, len = {}, {}, 0
  for _, piece in ipairs(unit) do
    local text = piece.text
    while text ~= "" do
      local fit = 0
      while fit < vim.fn.strchars(text) and len + dw(vim.fn.strcharpart(text, 0, fit + 1)) <= w do
        fit = fit + 1
      end
      if fit == 0 then
        table.insert(out, cur)
        cur, len = {}, 0
        fit = 1
      end
      local head = vim.fn.strcharpart(text, 0, fit)
      table.insert(cur, vim.tbl_extend("force", piece, { text = head }))
      len = len + dw(head)
      text = vim.fn.strcharpart(text, fit)
    end
  end
  table.insert(out, cur)
  -- every part but the last runs on into the next, with no space between
  for i = 1, #out - 1 do
    out[i].cont = true
  end
  return out
end

-- Cell text -> lines, each a list of units.
local function wrap(text, w)
  local out, cur, len = {}, {}, 0
  local function push(unit, uw)
    local add = (len > 0 and 1 or 0) + uw
    if len > 0 and len + add > w then
      table.insert(out, cur)
      cur, len, add = {}, 0, uw
    end
    table.insert(cur, unit)
    len = len + add
  end
  for _, unit in ipairs(units(text)) do
    local uw = unit_width(unit)
    if uw > w then
      for _, part in ipairs(cut(unit, w)) do
        push(part, unit_width(part))
      end
    else
      push(unit, uw)
    end
  end
  table.insert(out, cur)
  return out
end

local function split_row(line)
  local cells = {}
  local body = line:gsub("\\|", "\0"):gsub("^%s*|", ""):gsub("|%s*$", "")
  for cell in (body .. "|"):gmatch("(.-)|") do
    table.insert(cells, (vim.trim(cell):gsub("%z", "|")))
  end
  return cells
end

-- Narrow columns keep their natural width; the rest share what's left evenly.
local function fit(natural, avail)
  local widths, left, order = {}, avail, {}
  for i in ipairs(natural) do
    table.insert(order, i)
  end
  table.sort(order, function(a, b)
    return natural[a] < natural[b]
  end)
  for n, i in ipairs(order) do
    widths[i] = math.max(math.min(natural[i], math.floor(left / (#order - n + 1))), 4)
    left = left - widths[i]
  end
  return widths
end

---@param rows string[][] header first
---@param width integer columns available
---@param emit fun(line: string, marks: table[], ri?: integer, spans?: integer[][]) ri: the row a content
--- line belongs to; spans: each cell's { start, end, cont } bytes between its borders, end exclusive,
--- cont when a word cut at the column edge runs on into the next line
---@param esc? boolean backslash-escape markdown markers in cell text
local function draw(rows, width, emit, esc)
  local k = 0
  for _, r in ipairs(rows) do
    k = math.max(k, #r)
  end
  local natural = {}
  for c = 1, k do
    natural[c] = 1
    for _, r in ipairs(rows) do
      natural[c] = math.max(natural[c], unit_width(segments(r[c] or "")))
    end
  end
  local w = fit(natural, width - (3 * k + 1))
  local function rule(l, m, r)
    local parts = {}
    for c = 1, k do
      table.insert(parts, ("─"):rep(w[c] + 2))
    end
    emit(l .. table.concat(parts, m) .. r, {})
  end
  rule("┌", "┬", "┐")
  for ri, r in ipairs(rows) do
    local cells, h = {}, 1
    for c = 1, k do
      cells[c] = wrap(r[c] or "", w[c])
      h = math.max(h, #cells[c])
    end
    for li = 1, h do
      local line, marks, spans = "│", {}, {}
      for c = 1, k do
        local start = #line
        line = line .. " "
        local used = 0
        for ui, unit in ipairs(cells[c][li] or {}) do
          if ui > 1 then
            line, used = line .. " ", used + 1
          end
          for _, piece in ipairs(unit) do
            local s = #line
            line, used = line .. (esc and escape(piece.text) or piece.text), used + dw(piece.text)
            local e = #line
            if piece.code then
              table.insert(marks, { s, e, "RenderMarkdownCodeInline" })
              table.insert(marks, { s, e, "@markup.raw.markdown_inline" })
            elseif ri == 1 then
              table.insert(marks, { s, e, "RenderMarkdownTableHead" })
            else
              table.insert(marks, { s, e, "Normal" })
            end
            if piece.bold then
              table.insert(marks, { s, e, "@markup.strong" })
            end
            if piece.url then
              local hl = piece.bare and "@markup.link.url" or "@markup.link.label"
              table.insert(marks, { s, e, hl .. ".markdown_inline", piece.url })
            end
          end
        end
        line = line .. (" "):rep(w[c] - used) .. " "
        local units_here = cells[c][li] or {}
        spans[c] = { start, #line, units_here[#units_here] and units_here[#units_here].cont or nil }
        line = line .. "│"
      end
      emit(line, marks, ri, spans)
    end
    if ri == 1 then
      rule("├", "┼", "┤")
    end
  end
  rule("└", "┴", "┘")
end

---@class prompt_table.Rendered
---@field lines string[] what the viewer shows
---@field marks table[] { row, start_col, end_col, hl_group, priority, url? }, 0-based rows
---@field source table<integer, integer[]> viewer row (1-based) -> { first, last } source lines of its table
---@field line table<integer, integer> viewer row (1-based) -> source line of its table row; rules have none
---@field cells table<integer, table[]> viewer row (1-based) -> its cells' { start, end, cont } bytes, 0-based, end
--- exclusive; cont: the cell's text runs on into the next line mid-word
---@field escaped boolean? cell text is drawn backslash-escaped

-- Redraws every pipe table outside code fences in `lines` as a box grid `width` wide.
---@param lines string[]
---@param width integer
---@param opts? { escape?: boolean } escape: the grid goes into a markdown buffer (see top)
---@return prompt_table.Rendered
function M.render(lines, width, opts)
  local esc = opts and opts.escape
  local out = { lines = {}, marks = {}, source = {}, line = {}, cells = {}, escaped = esc }
  local i, fence = 1, nil
  while i <= #lines do
    local line = lines[i]
    local f = line:match("^%s*(```+)") or line:match("^%s*(~~~+)")
    if f and (not fence or f:sub(1, 1) == fence:sub(1, 1) and #f >= #fence) then
      fence = not fence and f or nil
    end
    if not fence and line:match("^%s*|") and (lines[i + 1] or ""):match("^%s*|[%s:|-]+$") then
      local first, rows = i, { split_row(line) }
      i = i + 2
      while i <= #lines and lines[i]:match("^%s*|") do
        table.insert(rows, split_row(lines[i]))
        i = i + 1
      end
      -- escapes are hidden but count toward wrapping: narrow until the widest raw line fits
      local drawn, w = {}, width
      for _ = 1, 5 do
        drawn = {}
        draw(rows, w, function(text, marks, ri, spans)
          table.insert(drawn, { text, marks, ri, spans })
        end, esc)
        local over = 0
        for _, d in ipairs(drawn) do
          over = math.max(over, dw(d[1]) - width)
        end
        if over <= 0 then
          break
        end
        w = w - over
      end
      for _, d in ipairs(drawn) do
        local text, marks, ri = d[1], d[2], d[3]
        table.insert(out.lines, text)
        local row = #out.lines
        out.source[row] = { first, i - 1 }
        -- the header is the first source line; body rows follow the delimiter line
        out.line[row] = ri and (ri == 1 and first or first + ri) or nil
        out.cells[row] = d[4]
        -- borders: the whole line, under the text marks
        table.insert(out.marks, { row - 1, 0, #text, "RenderMarkdownTableRow", 100 })
        for _, m in ipairs(marks) do
          table.insert(out.marks, { row - 1, m[1], m[2], m[3], m[4] and 120 or 110, m[4] })
        end
      end
    else
      table.insert(out.lines, line)
      i = i + 1
    end
  end
  return out
end

-- The markdown that viewer row `row` stands for, if a drawn table: a body row as its
-- table's header, delimiter and that row, so its cells keep their column names; the
-- header or a rule as the whole table.
---@param shown { lines: string[], source: table, line: table } render's source and line maps, and its input
---@param row integer viewer row, 1-based
---@return string[]?
function M.row_source(shown, row)
  local lines, at = shown.lines, shown.source[row]
  if not at then
    return nil
  end
  local line = shown.line[row]
  if not line or line == at[1] then
    return vim.list_slice(lines, at[1], at[2])
  end
  return { lines[at[1]], lines[at[1] + 1], lines[line] }
end

-- The text of a charwise selection that stays inside one drawn cell, borders and
-- padding dropped and escapes undone; a wrapped cell's lines are joined by a space,
-- or by nothing where a word too wide for the column was cut.
-- Nil when the selection leaves the cell, its table row, or the table.
---@param shown { line: table, cells: table, escaped?: boolean } render's line and cell maps
---@param rows string[] the viewer lines from[1]..to[1]
---@param from integer[] { row, col }: 1-based row, 0-based byte col of the first character
---@param to integer[] { row, col }: likewise, of the last character
---@return string?
function M.cell_text(shown, rows, from, to)
  local line = shown.line[from[1]]
  if not line then
    return nil
  end
  for r = from[1], to[1] do
    if shown.line[r] ~= line or not shown.cells[r] then
      return nil
    end
  end
  local function cell_of(row, col)
    for c, span in ipairs(shown.cells[row]) do
      if col >= span[1] and col < span[2] then
        return c
      end
    end
  end
  local c = cell_of(from[1], from[2])
  if not c or cell_of(to[1], to[2]) ~= c then
    return nil
  end
  local out, sep = "", ""
  for r = from[1], to[1] do
    local text, span = rows[r - from[1] + 1], shown.cells[r][c]
    local s = r == from[1] and from[2] or span[1]
    local e = span[2]
    if r == to[1] then
      e = math.min(e, to[2] + 1 + vim.str_utf_end(text, to[2] + 1))
    end
    local part = vim.trim(text:sub(s + 1, e))
    if part ~= "" then
      out = out .. (out ~= "" and sep or "") .. part
    end
    sep = span[3] and "" or " "
  end
  if shown.escaped then
    out = out:gsub("\\(" .. marker .. ")", "%1")
  end
  return out
end

return M
