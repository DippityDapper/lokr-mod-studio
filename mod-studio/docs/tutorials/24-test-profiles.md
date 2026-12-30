# 24. Test profiles, Go to and Run

## What you'll make

A **test profile** in the game, kept apart from your own profile and its save slots, and a run on it set up the way
you need for a test: an adventure started, the map jumped to the node you want, gold, items, heroes and unlocks as you
like, and snapshots to come back to. Your own saves are never touched.

## Before you start

- Mod Studio connected to the game ([tutorial 21](21-link-to-the-game.md)).

## Test profiles

1. Press the **Game** button under the top bar, then **More…** at the bottom of its panel, then **Test profiles**.
   (**Go to**, **Run** and **Snapshots** are beside it.) It shows which profile the game is on (**In use now**):
   - **Your own profile**: the game's own profile and save slots. **Go to** and **Run** are off while it is in use, so
     they can never change your saves.
   - **Throwaway**: a test profile that starts empty each time you use it, for a quick try.
   - **Saved test profiles**: kept under a name, to come back to.

   ![Test profiles, on your own profile](images/t24-profiles-own.png)

2. Press **Use a fresh throwaway**, or type a name under **Saved test profiles** (`boss tests`) and press **Make and
   use**. The game switches to that profile and opens its atlas. While a test fight goes on, the buttons read **Leave
   and use a fresh throwaway** and **Leave, make and use**: each switch leaves the fight first.
3. **Copy** makes a copy of a saved profile under a new name; **Delete** deletes one (it asks first, and the one in
   use can't be deleted). **From your save...**, at the right of the **Saved test profiles** heading, makes a saved
   test profile as a copy of one of your own save slots, which is only read, never changed.
4. **Back to your own profile** returns the game to your profile and its title screen, your save read again.

   ![Test profiles, on a saved test profile](images/t24-profiles-saved.png)

## Go to

5. Press **Go to** (under the **Game** button's **More…**, with a test profile in use). On the left, its sections:
   - **Start an adventure**: pick one from the list (search it), give a **Seed** (or leave it empty for any) and a
     **Difficulty** (**Normal** or **Easy**), and press **Start it**. It replaces the run there was on this profile;
     take a snapshot under **Run** first to keep it.

     ![Go to: starting an adventure](images/t24-goto-adventure.png)

   - **Map node**: on an adventure's map, while it waits for you: **The run is at Woods 2. Click a next node to jump
     there** (the nodes by the names the **Game** button gives them), or find any node under **Any node of the map**
     (type part of its name or id) and press its **Jump**, as if the party had walked there.

     ![Go to: jumping to a map node](images/t24-goto-node.png)

   - **Title or atlas**: back to the title screen or the atlas.

## Run

6. Press **Run** (under **More…** too), during a run on a test profile. Its sections are down the left, the one picked
   beside them:

   ![Run: gold, gems, food and fame](images/t24-run.png)

   - **Gold and more**: type an amount of **Gold**, **Gems**, **Food** or **Fame** and press **Set**.
   - **Items**: what the run carries; **Remove** one, or search and **Add** one.
   - **Heroes**: the party's heroes: **Level −**, **Level +**, or give them **XP** as a fight would.
   - **Party**: pick the heroes for the party (the section says how many fit) and press **Set the party**;
     **Recruit** adds a hero to the run, as the map's recruit does.
   - **Unlocks**: lock or unlock heroes, adventures and achievements, on the test profile only.
   - **Snapshots**: **Take** one with a name (`before the boss`; Return in the name presses **Take**) to keep the run as
     it is now, and **Restore** it later (asked first) to put the run back as it was. A name it can't have (more than 40
     letters, or letters other than letters, digits, spaces, `-` and `_`) is said under the name as you type, and
     **Take** stays off. Taking one with the name of a snapshot kept asks first: **Replace "before the boss"?** A name
     differing only in capitals (`Before the Boss`) is the same name, as it is on Windows, where it would be the same
     file: it asks too, and the snapshot keeps the name it had. With a comic or a book waiting on the map, the game
     takes it once that is clicked through (**Click through**), or after 20 seconds; the line at the bottom says so.
     **Snapshots** under **More…** opens this section straight away.
   - **Cutscenes**: skip the fight cinematic or comic playing, or play a quest's cutscenes on the node the party is on.
   - **Screenshot**: a picture of the game's screen at the width and height you choose, written by the game as a PNG.

   The line at the bottom of the window says what the game did. Some changes are only saved in the game once the
   window open in the game is closed; that line says so when it happens.

## If something goes wrong

- **"Only on a test profile":** the game is on your own profile. Press the notice's **Test profiles…** button and use
  a test profile.
- **"Not during a test fight":** leave the test fight first ([tutorial 23](23-test-fights.md)).
- **"No run is going on":** start an adventure with **Go to** first.
- **"the map is busy (a move or a cutscene)":** wait until the map waits for you.
- **"the game doesn't know this request":** the game is older than Mod Studio. Build it again
  ([tutorial 1](01-install.md)).

## Where next

- [Sharing your mod](25-sharing.md).
