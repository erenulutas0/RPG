# 95 - The owner's decisions of 2026-12-22

Answered in chat at about 23:50 on the decisions page the lead built that evening. The number in brackets is the page's.
"Built" says what the repository does today, "next" what the answer still asks for. A line moves to "done" when it is in `main`.

## Goes to players in the closed test

"On" is `DevelopmentStart.Shipped`: a release build has it without a file, and the word "off" in the file named turns it off in the Editor
and a development build. `ShippedGameFlowTests` plays the game as a player's phone has it.

| Decision | Answer | Built | Next |
|---|---|---|---|
| Floors 2 and 3: their own hordes and yard things (3, 4, 5) | into the game | merged into `lead-integrate-72`, no switch | the Unity gate |
| An interrupted climb asks at the start: go on, or begin anew (10) | this screen | **on** (docs/75 section 15, `resume.txt`) | a phone |
| Hints for a new player (12) | on in the closed test | **on** (`first-run.txt`) | a phone |
| Achievements, 45 of 60 winnable (13), and the eight new icons (14) | on in the closed test, the icons in | **on** (docs/76, `achievements.txt`) | a phone |
| The settings page (15) | this one in the release | **on** (`settings.txt`) | a phone |
| Credits (16) | **no names** | the page carries only the licences | its title says "credits": a word to change, for the owner's text list |
| Sound (19) | add the module | `com.unity.modules.audio` is in the manifest, and Unity plays the sounds in its tests | the owner listens on a phone, then on for players (`sound.txt`) |
| The first release's content (24) | **the four new heroes and floors 4-5 are in it** (the lead had recommended leaving them out) | **on**, with docs/70's three shared weapons on the cards: every read of the climb and of the bosses had the heroes and those weapons together. Six heroes made the choice page too narrow, so it has two rows now; the result names a hero a run opened; Sable opens on floor 3's own elite | the owner looks at the choice page; a phone |
| The first closed test (22) | without the ad, purchase and analytics SDKs | nothing of them is in the build | the store forms say "no data collected" (docs/store) |

## Tried on a phone first

The plan of that session, with everything else that waits for a phone: docs/96.

| Decision | Answer | Next |
|---|---|---|
| The battle screen's legibility (11) | try it on the phone, then switch it on | `hud-clear.txt` in the next development build |
| Enemy pictures compressed further (25) | decide by eye on the phone | both builds are ready (docs/96, step 7): 138.8 MB without, 133.1 MB with it |

## Changes to make

| Decision | Answer | Next |
|---|---|---|
| Gate bosses and floor 1's pit (20) | both, after the confirmation | **on**: the read on seeds 32001-35200 passed (docs/82 section 9.8). Of 100 climbs the clumsy finish 73 (59 before), the careful 98 (97) |
| Shared weapons in the arena (21) | a second coefficient for each hero, and no Ember Mines until they have a rule there | **on** (docs/74 section 15): table version 6. Two decisions of the lead with it: Orr's Groundbreak cashes no banked damage with a shared weapon (he won every close fight), and every weapon of the table is open to every player in the arena |
| The arena's hero choice (17) | layout B | built: B is the only layout, and the six heroes' arena is on for players (docs/74 section 15) |
| Installed size (26) | do it | **built** (`AndroidLibraryPackaging`, docs/84 section 6 point 1): the libraries run from the APK, 138 to about 121 MB; one start on a phone is still to prove it |
| Pushing the game's code (2) | when the Unity tests pass | the gate, then `main` |

## Settled words and looks

- The map choice page: its layout, the names (Kule, Güneş Çölü, Gök Rıhtımı), every line of docs/94's table, the two lines for a hero lost
  to the sand or with a bridge, the two new goal lines (6, 7).
- The maps open in the order docs/94 has: the desert after the Tower's floor 1, the quay after the desert's (8).
- The gate bosses' names: Tartıcı and Liman Reisi (9). Their spoken lines and their looks are still to be shown.
- The store pictures' order and words (18). Pictures 1, 3, 4 and 6 are to be taken again from the game.
- A player who cannot sign in and asks by letter for deletion gets the one answer everybody gets, and 14 days pass before it (23). The lawyer is
  asked too.

Still open: the 204 and 74 Turkish texts of the two review pages.
