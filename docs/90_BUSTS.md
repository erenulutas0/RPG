# 90. Busts of the heroes and the bosses

Built 2026-12-22 after the owner accepted the looks (the character round of 2026-12-22): the heroes in the game's drawn line, Sable
with her eyes in the hood's shadow, a glad and a beaten face for the Vanguard and Ilya, and the bosses' portraits beside their words
and on the defeat screen. No rule, number or text changes.

## Where they show

| Place | What | Code |
|---|---|---|
| Hero cards (map choice), the forge's hero chooser, the arena's hero cards | The hero's bust, 1.35 times the well's height and cut by it, over a glow in the hero's colour | `BustWell` |
| The saved run's card | The hero's bust, whole | `ResumeOfferView` (its portrait alone changed) |
| A gate boss's line | The boss's bust in a corner of the free band, the words on the smoked band beside it | `BossBarkView` |
| The result | At the left of the cause, the progress and the gold: the boss that felled the hero, else the hero's own face | `RunResultView.Portrait.cs` |

`BustLayout` holds the numbers (tested without a scene), `BustArt` finds the pictures.

## Files

`Resources/Portraits/<definition id>.png`, 512 px, ASTC 6x6 on Android (about 155 KB each with mipmaps, 3 MB for all twenty):

- `hero_<id>.png`: the definition's `_portrait`. It was the rendered set's south idle until now.
- `hero_<id>_victory.png`, `hero_<id>_fallen.png`: only the Vanguard's and Ilya's exist. Another hero shows its plain portrait until
  its faces are made.
- `enemy_<id>.png`, `enemy_<id>_phase2.png`: the five gate bosses. Read when the boss first speaks, so only on its own floor.
- `Glow.png`: the light behind a bust, tinted in code (`BustArt.Light`).

The bosses were painted in the soft look; they are redrawn here with the heroes' own line script (`gameline.py`) from the same renders
and raw data, so both stand together. Their feet fade over the last tenth, for the band behind the words.

## The boss's corner

A boss with a bust no longer speaks over its head. The block (270 units of bust and the words) takes the first of four corners - above
left, above right, below left, below right, under the boss's bar and off the HUD's panels - that is clear of the mark on the ground and
of the boss's own body. It keeps that corner for the whole line, unless a mark reaches it; then it takes the next clear one, and hides
when none is. On the right the bust stands at the right end, so the clock in the middle stays free. The bust is the second phase's from
the moment the boss is in it, also for its last words.

## The result

A defeat by a boss's blow, or by one of its own hazards (Nine's toll, the Astronomer's called ash and beam), shows that boss. The pit,
a floor's own rule and an ordinary enemy show the hero's beaten face; a victory and an extraction its glad one. The three lines beside
the portrait are set from the left and are 504 units wide instead of 844. Rows keep their heights, so nothing below moves.

## Not yet seen

The Unity licence had lapsed when this was built: it compiles against the game's libraries and the layout's own tests pass, but no
Unity test has run and nobody has seen it on a phone. On the first run look at:

1. `BustAssetTests`, `BossBarkFlowTests`, `RewardOfferFlowTests`, `AchievementFlowTests`, `FoundryRunEndFlowTests`,
   `PaintedScreensFlowTests` and `TurkishScreensTests`.
2. A hero card, chosen and not chosen: the face clear of the well's lip.
3. A boss's line while its mark is down: the corner it moves to.
4. The longest Turkish cause beside the portrait, on the shortest screen.
