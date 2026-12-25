return {
  -- Hide a recipe once you have crafted it, when it makes one of the kinds under oneTime.
  smart = true,

  -- Hide or unhide the recipe under the mouse, for good in this world.
  hideKey = "SHIFT+F9",

  -- Show every hidden recipe, tinted, until pressed again or the bench is closed.
  showKey = "SHIFT+F10",

  -- The game's own item kinds (EPalItemTypeB) that you keep forever, so one is enough.
  -- Add "Glider" to hide crafted gliders too.
  oneTime = {
    "Essential_AdditionalInventory", -- bags
    "Essential_PalGear", -- saddles and other Pal gear
    "Essential_Lamp", -- lanterns
    "Essential_UnlockPlayerFuture", -- feed bags, lockpicking tools, weapon slots
  },
}
