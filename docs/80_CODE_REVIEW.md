# 80 - A review of the game's code (2026-12-15)

docs/73 task 34: bugs a player would meet, not style. Five sections, one PR each. This branch holds section (e); sections (a) to (d) are
their own PRs, and the lead joins the page as they merge.

## (e) The UI: leaks over a scene reload, events never unsubscribed, work each frame, text not from the string table

**No leak, double action or untranslated text could be proven.** The UI is defensive throughout.

**Subscriptions.** Every `+=` on a static or long-lived event has its `-=` in the right callback: `Loc.Changed`,
`MonetisationRuntime.Changed`, the burn and bleed statuses, `Camera.onPreCull` / `onPostRender`, `SceneManager.sceneLoaded`.
- The `+=` and `-=` of all 162 files were compared by script, then each pair's method was checked.
- Where the subscribe is in Initialize and the unsubscribe only in OnDestroy, the view is added to an already active object.
- The `Profile.Changed` subscription in `AnvilView.Open` is guarded, so it does not stack.

**Scene-lifetime events** (RunState, encounters, profile, upgrades) die with the scene on `RestartRun`, and the views die with them.

**Every way out of a screen** checks an input delay and `interactable`, and `RestartRun` refuses a second call. The handlers checked:
- RunResultView: restart and forge;
- RelicForgeView: start;
- MapChoiceView: choose, arena, hero, tier;
- CatchUpAutoPickView: auto-pick;
- SkipVideosButton: tap;
- RunChoiceView: choice;
- PauseView: resume.

**Text written each frame** is rewritten only when its value changes.

**Every `.text =`** goes through `Loc` or a definition that wraps it.

| # | Where | What would be seen | How sure | Done |
|---|---|---|---|---|
| e1 | `UI/Duel/ArenaText.cs` `Speed`, called every frame from `DuelPlaybackView.Render` (line ~680) | Nothing on screen. Two small strings every frame of a duel replay (about 120 a second), so pressure on the garbage collector; the label itself was only rewritten on change | Sure (the call chain read) | **Fixed.** The few speeds' strings are built once. Test: `CodeReviewUiTests.TheSpeedLabelIsBuiltOnce` failed first ("the same speed, the same string") and checks a thousand calls allocate nothing |
| e2 | `UI/Arena/OpenMapView.cs:104-105, 192`, labels from `Art/OpenMapGreybox.cs` `LabelOf` (838-853) | Developer letters ("E", "S", "A1", "P'", "#" and others) beside the open map's markers, not from the string table | Possible: only when the greybox plan carries labels, which the `Build(map, stone.IsComplete, !objects)` flag may turn off on painted floors (not checked). The file calls itself a greybox | **Not changed:** scene code, not compiled by `Tools/CombatChecks`. Hide the labels outside development builds, or give the letters keys; that is the lead's |

**Looked at and left out:**
- **Loadout badges keep the old language after a mid-run switch:** by design; `LanguageToggleView` says a scene's text follows on the next
  load.
- **The catch-up summary's ": ", ", " and " x":** punctuation only.
- **The Anvil's "-" for an empty line:** a symbol.
- **`HallPropsView` searching each frame while it has no setup:** every build path makes it under a setup.

**What was read.**
- In full: RunResultView, its offer part, PauseView, ProfileNoticeView, BossRevealView, FloorClockView, RevealSkip, LocalisedLabel.
- The subscription, handler and per-frame parts of: AnvilView, ArenaScreen, DuelPlaybackView, MapChoiceView, CombatEffectsView,
  CatchUpAutoPickView, DangerReadoutView, SkipVideosButton, LanguageToggleView, LoadoutBadgesView, RelicForgeView, HeroChoiceView,
  RunChoiceView, AbilityButtonView, BleedMarksView, BossBarkView, BossFeelView, OpenMapView, HallPropsView and FoundrySurface. Also a sweep
  of every `+=`, `-=`, `.text =`, Update body, `AddListener` and static field in the 162 files.
- Not read beyond those sweeps: the region scenery generators and the character animators.
