# Play Console forms for the closed test (draft, 2026-12-22)

The first closed test ships **without** the ad, purchase and analytics SDKs (docs/59 section 7). These are the answers for
that build. `data-safety-answers.md`, `iarc-answers.md` and `reviewer-notes.md` describe the later build with the SDKs: when
the first SDK goes in, those answers replace these, **before** that build is uploaded.

What keeps these answers true: `ReleaseSurfaceTests` (no script sends data, no package does), and `Tools/Check-Release.ps1`
(the AAB asks for no permission, so Android itself lets it open no connection).

## 1. App content

| Declaration | Answer | Why |
|---|---|---|
| Privacy policy | {{POLICY_URL}} | Required even with nothing collected. The text: `closed-test-privacy-policy.md` |
| App access | All functionality is available without special access | No login. Instructions field: section 4 |
| Ads | **No, my app does not contain ads** | No ad SDK; a release build shows no offer |
| Advertising ID | **No** | The manifest has no `AD_ID` permission |
| Target audience | 13-15, 16-17, 18 and over | The lead's answer of 2026-11-19. Any group under 13 brings in the Families policy |
| Content rating | Section 3 | |
| Government app / Financial features / Health / News | No / none / none / No | |

## 2. Data safety

| Question | Answer |
|---|---|
| Does your app collect or share any of the required user data types? | **No** |
| Everything after it (types, encryption in transit, deletion) | Not asked after a No |

- "Collect" means sending data off the device; data handled only on the phone is not declared
  ([Data safety](https://support.google.com/googleplay/android-developer/answer/10787469), read 2026-12-22).
- The save, the arena's save and the play log (`telemetry/events.jsonl` and two older parts, 256 KB each) stay in the app's
  own folder. Android's device backup, if the player has it on, is between the player and Google.
- Crashes and ANRs in Play Console come from Android itself, from players who share diagnostics, not from the app.
- A tester's e-mail or form answer reaches the owner outside the app; the policy names it.

## 3. Content rating (IARC)

`iarc-answers.md` holds the evidence. Three of its answers were wrong for today's build and are corrected here and there:

| Fact asked about | Answer | Why it differs |
|---|---|---|
| Violence against human-like characters | **Yes, not realistic, no blood** | The arena is in the release build: two heroes, human-looking, duel automatically. In the climb the enemies are creatures |
| Digital purchases | **No** | No store in this build |
| Shares personal information with third parties | **No** | Nothing leaves the phone |
| Violence / realistic / blood | Yes / No / None | Unchanged |
| Fear, sexuality, language, drugs, crude humour, gambling, paid random items | No | Unchanged. The anvil's chance is paid with gold earned in play |
| Users interact, share location, unrestricted internet | No | Unchanged; the arena's rivals are made on the phone |

Expected: **PEGI 12** (non-realistic violence towards human-like characters), PEGI 7 possible; ESRB Everyone 10+. A new
questionnaire is due when the SDKs come (purchases and sharing change).

## 4. App access, instructions field (English)

```text
No login, account or code is needed; every feature is open and the game plays offline. This version has no ads and no purchases. Tap Start run to play; the hero attacks automatically, drag to move, the round button fires the skill. The Anvil and the arena open from the first screen. To change the language, pause and tap Language.
```

## 5. Release notes, store texts, graphics

Paste from `StoreListing/text/<language>/`; `pwsh -File Tools/Check-Release.ps1 -TextsOnly` checks the limits. Release notes
go in one field, each language between its tags (`<tr-TR>` ... `</tr-TR>`, `<en-US>` ... `</en-US>`).

## 6. After 14 days: the production-access request

Play asks three groups of questions
([source](https://support.google.com/googleplay/android-developer/answer/14151465), read 2026-12-22). Collect the answers
during the test:

| It asks about | Keep |
|---|---|
| The closed test: how testers were found, how much they played, what they said | The invitation, the dates, the form's answers |
| The app: who it is for, what makes it worth playing | The store description |
| Readiness: what changed because of the test | A list: date, what a tester reported, the build that fixed it |
