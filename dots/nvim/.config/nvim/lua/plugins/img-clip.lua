-- Ctrl+V in a markdown buffer pastes a clipboard image as a file next to the
-- note, the way the Obsidian app does; any other clipboard content pastes as text.
-- p and P do the same from the + register (the default one, clipboard=unnamedplus),
-- the embed going below or above the line; anything else goes to yanky's put.
local put_image_or = function(key, after)
  return {
    key,
    function()
      if vim.v.register == "+" and require("img-clip.clipboard").content_is_image() then
        return "<Cmd>lua require('img-clip').paste_image({ insert_template_after_cursor = "
          .. tostring(after)
          .. ", insert_mode_after_paste = false })<CR>"
      end
      return after and "<Plug>(YankyPutAfter)" or "<Plug>(YankyPutBefore)"
    end,
    mode = "n",
    ft = "markdown",
    expr = true,
    remap = true,
    desc = after and "Put Image or Text After Cursor" or "Put Image or Text Before Cursor",
  }
end

local in_vault = function()
  return require("config.obsidian").vault(vim.api.nvim_buf_get_name(0)) ~= nil
end

return {
  "HakonHarnes/img-clip.nvim",
  cmd = "PasteImage",
  keys = {
    {
      "<C-v>",
      function()
        if require("img-clip.clipboard").content_is_image() then
          require("img-clip").paste_image()
        else
          vim.api.nvim_paste(vim.fn.getreg("+"), true, -1)
        end
      end,
      mode = "i",
      ft = "markdown",
      desc = "Paste Image or Text",
    },
    put_image_or("p", true),
    put_image_or("P", false),
  },
  opts = {
    custom = {
      {
        -- The backlog capture (config/backlog.lua): kept local and embedded by
        -- path, so an offline capture keeps it; `backlog add` uploads it to the
        -- attachments repo on filing and swaps the path for the URL.
        trigger = function()
          return vim.b.backlog_images ~= nil
        end,
        dir_path = function()
          return vim.b.backlog_images
        end,
        use_absolute_path = true,
        -- Unique within a second too, so a second quick paste can't overwrite the first.
        file_name = function()
          return os.date("%Y%m%d-%H%M%S-") .. vim.uv.hrtime()
        end,
        prompt_for_file_name = false,
        template = "![image]($FILE_PATH)",
      },
      {
        -- Inside a vault, match Obsidian: its attachment folder, its file
        -- names, and a ![[name]] embed, which it resolves by name alone.
        trigger = in_vault,
        dir_path = function()
          return require("config.obsidian").attachment_dir(vim.api.nvim_buf_get_name(0))
        end,
        file_name = "Pasted image %Y%m%d%H%M%S",
        prompt_for_file_name = false,
        template = "![[$FILE_NAME]]",
      },
      {
        -- A snacks.gh comment or issue body: uploaded to the private
        -- attachments repo and embedded by URL, since a local path means
        -- nothing on GitHub. Saved off the repo first, then removed.
        trigger = function()
          return require("config.gh_image").is_edit_buf()
        end,
        dir_path = (vim.env.XDG_RUNTIME_DIR or "/tmp") .. "/gh-upload-images",
        use_absolute_path = true,
        url_encode_path = false,
        prompt_for_file_name = false,
        template = function(args)
          return require("config.gh_image").upload_template(args)
        end,
      },
      {
        -- The Claude prompt pane: off the repo, with an absolute path Claude can
        -- Read from its own cwd. The embed makes snacks.image preview it inline.
        trigger = function()
          return vim.b.claude_prompt == true
        end,
        dir_path = (vim.env.XDG_RUNTIME_DIR or "/tmp") .. "/claude-prompt-images",
        use_absolute_path = true,
        prompt_for_file_name = false,
        template = "![]($FILE_PATH)",
      },
    },
  },
}
