# 46. Your own C# action

## What you'll make

Fire Slash with an action the game hasn't: **Drain life**, which takes health from the unit hit and gives it to Proto
Blade. You write it in C#, the language the game is made in. Mod Studio writes the script for you from a template, opens
it in your code editor, and compiles it the way the game does every time you save, so a mistake shows on the action's
card at its line before you ever start the game.

## Before you start

- Fire Slash in the advanced view ([tutorial 34](34-advanced-ability-editor.md)).
- A code editor. Mod Studio opens **Visual Studio Code** (or **VSCodium**) when it is installed, with completion for the
  game's code; without one it opens your computer's program for `.cs` files. Any text editor works.
- No programming background is needed to follow along, but the action's code is C#: the template shows the parts you
  change.

## Add the action

1. Open Fire Slash on the ability screen and press **Advanced** at the top of its card. A C# action is added in the
   advanced view's tree; the sentence view has no place for one.
2. In the tree, under **When it strikes**, click **+ Add an action**. The list of actions opens; its first row is
   **Add a C# action…**. Click it.
3. Type its name, `Drain life`. Under the field Mod Studio says what it makes of it: **Ability files name it DrainLife;
   its script is scripts/DrainLife.cs**. A name the game or another loaded mod already has is refused, with why.
4. In **What it does, in a line**, type `Takes health from the unit hit and gives it to its user`, then press **Add the
   action**.

   ![Add a C# action, its name and line typed](images/t46-name.png)

Mod Studio:

- writes `scripts/DrainLife.cs` into your mod from the template, your line as its summary;
- writes a project file beside it (`scripts/<your mod's id>.csproj`), which tells your code editor where the game's code
  is, so it can complete names and show mistakes as you type (the game never reads it);
- compiles your mod's C# as the game will;
- adds **DrainLife** to Fire Slash after the hit, with its two parameters, and picks it;
- opens the script in your code editor at the line where the action's work starts.

With **Play after every change** ticked, Fire Slash plays again on the stage: the orc loses 3 more health, and **What
happened** says so.

## Read the template

5. In your code editor, the script has:
   - `[AbilityActionType("DrainLife")]`: the name ability files use for the action.
   - `Execute`: what it does each time the ability runs it. It reads the unit using the ability (`caster`), the unit its
     `Target` parameter names (`target`) and the number its `Amount` parameter gives (`amount`), then, as an example to
     change, takes `amount` health from the target and gives it to the caster through the game's fight API
     (`FightControl`: health, statuses, turns and units; every member is in the game's `content-api.md`).
   - `GetParseConfig`: its parameters as ability files write them, each with its kind, its default and what it is.
     `GENERIC_EXPRESSION` takes a number, a formula such as `stat(%CASTER, #attackDamage)`, or a unit by `%name`;
     `STRING_EXPRESSION` takes words.
6. Back in Mod Studio, the action's panel shows its parameters as fields, **Who** (`Target`) and **Amount**, under a
   card **Your C# action**: **Compiles: the game loads it**.

   ![Drain life compiling, its parameters as fields](images/t46-compiles.png)

## A mistake, and where it is

7. In your code editor, delete the `;` at the end of the line `float amount = ...` and save.
8. Within a moment Mod Studio compiles it again. The card says **Doesn't compile: 1 error. The game leaves out all of
   the mod's C# until it is fixed**, and under it **Line 30, column 57: ; expected (CS1002)** with **Open at this
   line**. The tree marks DrainLife, the problems chip counts it, and **Checks** on the right says the same in words:
   the game would leave DrainLife out, so Fire Slash wouldn't load at all.
9. Press **Show the script**: the script, read-only, each mistake marked on its line. **Bigger…** shows it full size.

   ![A mistake, on its line](images/t46-mistake.png)

10. Put the `;` back and save. The card says **Compiles** again, and Fire Slash plays with your action.

## Give it a new parameter

11. In `GetParseConfig`, add a line before `Amount`'s:

    ```csharp
    { "Message", new ParseConfig { kind = "STRING_EXPRESSION", optional = true, description = "Said in the log" } },
    ```

    and save. The action's panel shows **Message** as a field (**not set**, with **Set**), its description under it.
    Use it in `Execute` as the others are: `parameters.TryGetValue("Message", out IExpression message)`.

## Other C# of your mod

12. On your mod's page, at the end, **C# scripts** lists each script with whether it compiles and its mistakes.
    **New script…** writes other C# from a template: code that runs when the game loads your mod, on the game's events
    (fights, deaths, the map, saving), on a hotkey, a menu button, settings of your mod in the game's options, a
    function abilities' formulas can call, or C# run on an ability's events. Pick one, name it and press **Make
    script**; it opens in your code editor and is compiled every time you save, as actions are.

    ![Your mod's C# scripts](images/t46-scripts.png)

13. To take a script out of your mod, press **Delete the script…** on its card. Mod Studio asks first, and names any
    ability that uses an action the script declares (that ability stops loading until you take the action out of it).
    The game stops loading the script the next time your mod reloads; a copy it has already loaded stays until the
    game restarts.

## Good to know

- Your C# is compiled by the game whenever it loads your mod (it never needs Unity or a build step). One script that
  doesn't compile leaves **all** of the mod's C# out, so every C# action of the mod is missing until it is fixed.
  Meanwhile the action's panel still shows its parameters as fields, read from `GetParseConfig` as you wrote it (each
  setting as words in quotes, `optional` as `true` or `false`), under **... the game leaves it out until the errors
  below are fixed**.
- The settings file's `"codeEditor"` (in Mod Studio's `studio-settings.json`) picks another editor: a program, or a
  command with `{file}`, `{line}` and `{folder}` in it, such as `"kate --line {line} {file}"`.
- The game's guide to mods' C# is `docs/modding/mod-csharp.md` in the game's files; `content-api.md` lists every part
  of the game a mod's C# can use.
