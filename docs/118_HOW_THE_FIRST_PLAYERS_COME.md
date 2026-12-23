# 118 - How the first players come (2026-12-24)

LIST-6 task 91. The question: what did small games like ours (solo developers or tiny teams, mobile or PC-to-mobile, survivor-likes
and other roguelites) do in the three months before and after release, and what did it bring? The answer below is in three parts: five
ranked actions, a four-week calendar of one hour a day, and a stop number for each action. The evidence follows them.

All research was reading only. No accounts were opened, nothing was posted, nobody was contacted and no forms were filled in. In every
search the game was called "the game" or "Cryptforge".

**Labels.** Every number has a label:
- **[M]** measured: the developer's own data, or a platform's own counter (forum views, Play Console).
- **[C]** claimed: press, vendors, platform marketing, third-party estimates, or a developer's statement with no data behind it.
- **[G]** our guess.
- **[rule]** a platform rule or specification, taken from the official page.

"Read 2026-12-24" means the page was read today and shows no date of its own.

**What this page assumes about the game** (from the repo): it is free with rewarded videos (docs/58) and ships in Turkish and English
(docs/59). The personal Play account opens only when a release candidate exists (docs/59). The first closed test runs without SDKs
(docs/95). Clips are upright (portrait), as docs/97 says. The owner's report of 2026-11-18
(`docs/research/2026-11-18_release_path_owner_report.md`, section 4) already collected some Turkish examples. This page cites a few of
them and marks them "via the owner's report", because Reddit and Technopat refuse automated reading and they could not be re-checked
here.

**The one-paragraph answer.** For a game nobody knows, most installs come from Google Play itself, not from posts. Snowlings (solo
developer, December 2026) got 85 of its 94 launch-week installs from "Google Play explore", and its own posts brought almost nothing
[M, [dev.to, 2026-12-09](https://dev.to/nesimrazon/a-solo-android-game-launch-in-numbers-the-first-week-on-play-2eka)]. So the store
page comes first. Next is the forced closed test, which brings the first real players and the first reviews. Short clips can bring a
lot, but they are a lottery. Pre-registration and Google's indie featuring request cost little, but only pay off if something points
people at them. Most of the strong evidence in this genre comes from Steam (demos, Next Fest, streamers), and Android has no
equivalent of those, so all of this is a direction and not a promise.

---

## 1. The five things with the most effect for the least work (ranked)

| # | What | Work | Why it ranks here (short) | Stop number (details in section 2) |
|---|---|---|---|---|
| 1 | **A Turkish + English store page built for Play's own traffic**: 25-30 s video, at least 3 upright screenshots, an 80-character short description in each language | 6-10 h once, then 1 h a week of reading | For an unknown game, installs come mostly from Play explore and search. The video autoplays muted on the page | Stop editing once the Turkish CTR reaches the Console's peer median, or after 3 one-change tries that each move it less than 2 points |
| 2 | **The closed test recruited in public Turkish places** (DonanımHaber's Oyun Geliştirme board, Technopat, r/TurkOyunSektoru, university clubs, friends), each tester asked one concrete question | 4-6 h over two weeks | It is required anyway (12 testers for 14 days). It brings the first real players, the first bug list and the people who will leave the first reviews | Stop recruiting at 15 opted in. If two forum posts bring fewer than 5 opt-ins in 7 days, stop the forums and use friends and clubs |
| 3 | **Short upright clips: one file posted to Instagram Reels, YouTube Shorts and TikTok, 3 a week** | 45-60 min a clip | The highest ceiling for no money (130k installs for Secret Shuffle). In Turkey Instagram reaches more people than TikTok. Most clips die below 1,000 views | After 12 clips: if they brought fewer than 30 store visitors (UTM), stop making that kind of clip |
| 4 | **Pre-registration in Türkiye for 3-6 weeks, with one "pre-registration open" note** to the Turkish weekly bulletin and to mobile sites | 2-3 h | Gives every post a place to point before release. Eligible phones install the game by themselves on launch day, and there is a news hook. Conversion ranges from 8 % to 50 % | Fewer than 100 pre-registrations after 21 days: stop pointing posts at it and release. Fewer than 30 % installing within 14 days: skip it for the world launch |
| 5 | **Google Play's "Indie Games / Up-and-Coming" featuring request** | 15 min | Almost no work. The cost of skipping it is a possible featuring slot. But we have no measured data for this collection | One request inside the 10-week window. No featuring by two months after release: stop. Ask again only with a big update and a rating of 3.8 or more |

The **weakest evidence** in the five is in #5 (no measured result for this collection, only a 2014 featuring of a different kind) and in
the Turkish part of #3 (no Turkish developer has published clip-to-install numbers).

Just outside the five: Reddit posts and international mobile press, which belong to the world launch more than to Türkiye; writing to
creators (cold outreach mostly goes unanswered, section 3.5); and Ekşi Sözlük (no published self-promotion rule found, and the risk is
reputational). Discord is blocked in Türkiye (section 3.3).

### 1.1 Evidence for each of the five

**#1 Store page.**
- Snowlings, a solo Android app: 94 launch-week installs, 85 of them from Google Play explore. A Product Hunt launch got 2 points and
  2 site visitors. Over 28 days the listing had about 15,100 impressions and 133 acquisitions [M,
  [dev.to, 2026-12-09](https://dev.to/nesimrazon/a-solo-android-game-launch-in-numbers-the-first-week-on-play-2eka)]. That is about
  0.9 % of impressions, our arithmetic.
- Cats vs Pigs, a 4-person team, ran a Google Play open beta in 2018 with no announcements or ads, only a keyword-rich page, promo
  screenshots and a video. It got 5,432 installs in about 3 weeks. Page-view-to-install was over 54 % overall and over 77 % from
  external links [M,
  [Game Developer, 2018-08-23](https://www.gamedeveloper.com/business/google-play-open-beta-a-way-for-a-mobile-indie-to-get-thousands-of-organic-installs)].
- How mobile players say they find games:
  - Mistplay (US, Canada, UK, 3,000 of its own users, Q2 2024): in-game ads 67 %, app store search 37 %, friends 25 %, social media ads
    18.9 % [C, vendor sample,
    [GameDev Reports, 2024-10-31](https://gamedevreports.substack.com/p/mistplay-mobile-gaming-growth-report)].
  - YouGov (Great Britain, mobile gamers): online shops 43 %, friends 38 %, streamers and YouTubers 27 % [C,
    [YouGov, 2024-05-31](https://yougov.com/en-gb/articles/49577-from-friends-to-influencers-how-do-britons-discover-new-video-games)].
- Google's specifications for games [rule, [Play Console Help, read 2026-12-24](https://support.google.com/googleplay/android-developer/answer/9866151?hl=en)]:
  - Short description: 80 characters.
  - Feature graphic: 1024x500.
  - At least three 9:16 screenshots (minimum 1080x1920) or three 16:9 screenshots are needed to appear in the screenshot-based
    recommendation formats.
  - The preview video "may autoplay inline with muted audio up to 30 seconds". It should show play within the first 10 seconds.
  - "Your game requires a preview video to be shown in certain parts of Google Play."
- What the listing must not do [rule, [Play Console Help, read 2026-12-24](https://support.google.com/googleplay/android-developer/answer/13393723?hl=en)]:
  - Make "misleading or irrelevant references to other apps". So the Play text must not say "like Vampire Survivors". Clips and posts
    can.
  - Use "#1" claims.
  - Reuse text-bearing screenshots across languages: each language needs its own.
- Translation: Google machine-translates a listing into 29 languages "at no cost" [C,
  [Google Play, read 2026-12-24](https://google.play/business/translationservices/)].
- Small changes can matter. A Japanese free-to-play developer reported that one changed line in the store description raised installs
  by 7 % [C, second-hand, [Automaton, 2026-07-03](https://automaton-media.com/articles/newsjp/20260703-453240/)].
- Since June-July 2026 the Console measures the listing by **unique install, open and pre-registration clicks ÷ visitors** (CTR). It
  can filter by country, show peer benchmarks, and show `utm_source`/`utm_campaign` under "Ads and referrals" [rule,
  [Play Console Help, read 2026-12-24](https://support.google.com/googleplay/android-developer/answer/9859173)].

**#2 The closed test as the first community.**
- The rule: personal accounts created after 13 November 2023 need at least 12 testers opted in for the 14 days before applying for
  production access. Pre-registration only becomes available after that [rule,
  [Play Console Help](https://support.google.com/googleplay/android-developer/answer/14151465);
  [pre-registration help, read 2026-12-24](https://support.google.com/googleplay/android-developer/answer/9859047?hl=en)].
- Turkish forums give hundreds of views and a handful of replies:
  - A solo developer's word game on DonanımHaber's "Oyun Geliştirme" board showed 435 clicks and 4 replies [M, forum counter,
    [DonanımHaber, thread of 2025-09-11](https://forum.donanimhaber.com/byde-kelime-oyunu-binlerce-bulmaca-sonsuz-kelime-mobil-android--162106087)].
  - A Technopat test call in April 2026 showed about 328 views and 12 replies. Readers questioned whether the game and the developer
    were real, and the developer had to add screenshots [M, forum counter, via the owner's report;
    [thread](https://www.technopat.net/sosyal/konu/yeni-yapilan-oyunu-deneyebilir-misiniz.4094731/)].
  - Lesson [G]: post real footage and one concrete question, and expect about 1-4 % of viewers to reply.
- Testers are also the first reviews, and featuring request #5 asks for an average of 3.8 or more [rule, see #5].

**#3 Short upright clips.**
- Secret Shuffle, a 2-person mobile team, used no paid ads:
  - Its sixth video was the first to pass 1 million views. The best reached 6.9 million on TikTok and 1.3 million on Reels.
  - In total it had about 130k installs and 2.3k purchases [M,
    [GameDiscoverCo, 2023-02-01](https://newsletter.gamediscover.co/p/winning-at-game-discovery-on-tiktok)].
  - The developer later called it "a lottery" that could not be repeated [C,
    [mobilegamer.biz, 2023-03-08](https://mobilegamer.biz/app-store-discovery-is-dead-so-what-do-indies-do-now)].
- Megabonk, a solo survivor-like on PC:
  - A Short posted from a fresh, anonymous account in January 2025 got 20,000 views in two days.
  - Short devlog clips continued while reception of the first trailer was "lukewarm".
  - The demo at Next Fest (February 2025) reached 60,000 downloads. The game released on 2025-09-18 in 17 languages and sold 4 million
    [C, [Inven Global, 2026-12-20](https://www.invenglobal.com/articles/30293/how-anonymous-indie-hit-megabonk-succeeded-the-experiment-of-a-37m-subscriber-youtuber-hiding-his-identity)].
  - Caveat: the developer was a very large YouTuber, so his skill with video is far from typical.
- On PC, a viral clip brings roughly 0.5-2 % of its views as wishlists:
  - The Matriarch: one TikTok with about 1M views took the game from under 500 to about 23,000 wishlists [M,
    [Game Developer, 2022-04-08](https://www.gamedeveloper.com/game-platforms/from-400-to-20-000-wishlists-with-1-video-how-tiktok-can-make-your-game-go-viral)].
  - I Just Want to be Single!!: 571k views brought 2,900 wishlists, about 0.5 % [M,
    [How To Market A Game, 2022-02-07](https://howtomarketagame.com/2022/02/07/seven-great-tips-for-marketing-your-indie-game-on-tiktok/)].
- The counter-evidence on mobile:
  - A free Android puzzle game: about 1.5M views across Reels, TikTok, YouTube and Facebook brought about 15 link clicks and 69 Play
    visitors in 28 days [M, developer's Reddit post, via the owner's report;
    [link](https://www.reddit.com/r/googleplayconsole/comments/1xit5o5/)].
  - "Most organic videos get under 1,000 views" [C,
    [presskit.gg, 2026-02-02](https://presskit.gg/field-guides/tiktok-indie-game-marketing)].
  - Lesson [G]: clips work when the game is the joke, the shock or the satisfying loop. On Android the step from clip to store is
    weak, so a clip needs the game's name on screen and a profile link.
- Reach in Türkiye (ad reach, October 2025 data): Instagram 62.3M, YouTube 57.9M, TikTok 44.9M (18 and over) [C,
  [DataReportal Digital 2026 Turkey, 2025-11-08](https://datareportal.com/reports/digital-2026-turkey)]. So the same file belongs on all
  three, with Reels at least as important as TikTok.
- Cross-posting advice: post the same video 1-2 days apart without the TikTok watermark, because other platforms suppress it. Shorts
  can be found through YouTube search for months [C, presskit.gg, as above].

**#4 Pre-registration.**
- Mechanics [rule, [Play Console Help, read 2026-12-24](https://support.google.com/googleplay/android-developer/answer/9859047?hl=en)]:
  - At most 90 days per country.
  - Push notification at launch, and auto-install on eligible phones (any network up to 200 MB, Wi-Fi only from 200 MB to 2 GB).
  - The "Conversions" figure counts those who installed within 14 days.
  - At most two apps in pre-registration at a time.
- Google advises turning it on "3-6 weeks before your planned launch date" [C,
  [Google Play, read 2026-12-24](https://google.play/business/pre-registration/)].
- The optional reward must be set up before the campaign starts and cannot be edited later. Failing to deliver it can get the app
  suspended [rule, [Play Console Help](https://support.google.com/googleplay/android-developer/answer/9859454)].
- How many pre-registrants install:
  - Nexon, a big MMORPG publisher: historically about 50 % of pre-registrations installed, and a reward raised that by 20 % [C, Google's
    case study, [Android Developers Blog, 2019-08](https://android-developers.googleblog.com/2019/08/nexon-increases-day-60-retention-and.html)].
  - A small app team that bought pre-registrations with ads: 16,171 pre-registrations for about US$20-22k, then 1,371 installs, about
    8.5 % [M, [Hacker News thread, 2023-07-13](https://news.ycombinator.com/item?id=36712564)].
- What small roguelites got:
  - Meteorfall: Krumit's Tale (premium mobile roguelite, 2020) had 3,289 Play pre-registrations and 859 iOS pre-orders. Net revenue was
    $92,300 in about two months, 43 % of it from Android, and Android showed "a stronger long tail" [M,
    [Game Developer, 2020-11-02](https://www.gamedeveloper.com/business/ios-android-sales-deep-dive-meteorfall-krumit-s-tale-)].
  - Its developer lost several days because the pre-registration track is separate from the release [M, same source].
- Small roguelikes opening pre-registration were reported by Pocket Gamer, Droid Gamers and GamingonPhone in 2025-2026 (for example
  [Dice of Kalma](https://www.pocketgamer.com/dice-of-kalma/pre-registration-android-ios) and
  [Meteorfall: Rustbowl Rumble](https://www.droidgamers.com/news/meteorfall-rustbowl-rumble-pre-registration/)) [C]. No counts were
  published.

**#5 The featuring request.**
- Google's form "Indie Games / Up-and-Coming Apps Featuring Request" [rule,
  [Google Play Help, read 2026-12-24](https://support.google.com/googleplay/contact/indie_corners?hl=en)]:
  - Team of 1-15 people.
  - Average rating 3.8 or more.
  - "If your game will not be launched within the next 10 weeks, please hold off submitting this form."
  - Featuring "will be 1-2 months after the release date".
  - Eligible countries are not stated.
- More than 380 games had been featured in Indie Corner by 2017 [C,
  [Android Developers Blog, 2017-09](https://android-developers.googleblog.com/2017/09/there-are-increasing-growth.html)].
- The only measured featuring effect we found is old and of a general kind. Battlestation: First Contact was featured two days after
  launch: it peaked at about 20,000 downloads a day for a couple of days, then fell to about 900 a day, for "a little over 100 000"
  installs in total [M,
  [Game Developer, 2014-11-05](https://gamedeveloper.com/business/google-featured-our-indie-android-game-how-battlestation-first-contact-got-a-nice-boost-of-downloads-)].
- A 2023 counterpoint: "the app stores … have really lost a lot of their marketing power" [C, Secret Shuffle's developer,
  [mobilegamer.biz, 2023-03-08](https://mobilegamer.biz/app-store-discovery-is-dead-so-what-do-indies-do-now)].

---

## 2. When to stop each one

The stop numbers are our guesses [G], anchored on the measured cases above. Measure each in the Play Console with the **Türkiye**
filter and one `utm_campaign` per channel.

| # | Measure | Stop (or change) when | Anchor |
|---|---|---|---|
| 1 Store page | CTR = unique install (or pre-registration) clicks ÷ store-listing visitors, Türkiye | Check after each **500 Turkish visitors**. If CTR is below the Console's peer median, change **one** thing: the first screenshot, the video's first 5 s, or the icon. **Stop editing** when CTR reaches the median, or after **3 changes that each moved it less than 2 points**. Cap: 10 h before the first 500 visitors | Cats vs Pigs page-to-install 54 % [M, 2018]. Benchmarks exist in the Console [rule]. Small samples are noisy [G] |
| 2 Closed test | Testers opted in (Console) per recruiting post | **Stop recruiting at 15 opted in** (a margin over 12). If **2 forum posts bring fewer than 5 opt-ins within 7 days**, stop forum recruiting and fill from friends and university clubs (docs/59 asks for 18-24) | 328 views / 12 replies and 435 clicks / 4 replies on Turkish forums [M] |
| 3 Clips | Views per clip, and store visitors with `utm_source` = each platform | After **12 clips** (4 weeks): if all 12 together brought **fewer than 30 store visitors**, stop that kind of clip. Change the hook, not the amount. If they brought **fewer than 5,000 views in total**, keep only the platform with the most views per clip. If one clip passes **50,000 views**, make three more like it | Most organic clips under 1,000 views [C, 2026]. 1.5M views → 69 visitors [M, via the owner's report]. 0.5 % of views → wishlists on PC [M, 2022] |
| 4 Pre-registration | Pre-registrations (Türkiye), then the Console's "Conversions" (installed within 14 days) | **Fewer than 100 pre-registrations after 21 days:** stop pointing posts at it and release; do not wait the 90 days. After launch, **conversion below 30 %:** skip pre-registration for the world launch | 50 % big publisher [C, 2019]; 8.5 % paid traffic [M, 2023]; Google's 3-6 weeks [C] |
| 5 Featuring request | Featured or not | **One request** inside the 10-week window. **Not featured by 2 months after release** (Google's own "1-2 months"): stop. Ask again only with a major update and a rating of **3.8 or more** | Google's form [rule] |

For posts outside the five (forums, Reddit): if **3 posts in one place each get fewer than 10 upvotes or replies, and fewer than 20
store visitors together**, stop posting there [G].

---

## 3. What the comparable games did, channel by channel

### 3.1 The cases, before and after release

| Game (team, platform, year) | Before release | After release | What it brought | Label, source |
|---|---|---|---|---|
| Megabonk (solo, PC survivor-like, 2025) | Shorts and devlogs from a new anonymous account from January 2025; Next Fest demo in February 2025; release moved two weeks to avoid a big launch | 17 languages; streamers | Short: 20k views in 2 days. Demo: 60k downloads. 4M sold | [C] [Inven Global, 2026-12-20](https://www.invenglobal.com/articles/30293/how-anonymous-indie-hit-megabonk-succeeded-the-experiment-of-a-37m-subscriber-youtuber-hiding-his-identity) |
| Vital Shell (solo part-time, PC bullet heaven, January 2026) | Store page 217 days before; demo 4 months before; Next Fest; cold creator outreach "barely got any responses" | Word of mouth; a bundle offer | 240 wishlists at page launch; +2,187 from Next Fest; 17,826 at launch; over 1,500 reviews | [M] [How To Market A Game, 2026-05-19](https://howtomarketagame.com/2026/05/19/2026-state-of-bullet-heavens-how-vital-shell-succeeded/) |
| Brotato (solo, PC, 2022) | 3 months of work on a demo; two Steam festivals | Streamers | 40,000 wishlists before early access | [C] [press release, 2023-06-23](https://www.gamespress.com/Brotato-10-Release) |
| Graveyard Gunslingers (solo, PC, 2024) | Wrote to 150 YouTubers (a handful covered it); demo updates; three festivals | Fixes for the themes of negative reviews | Wishlists 2k → 6k in a month; festivals +650, +588, +1,400; about 12k at launch; 5.7-6.1k copies; Chinese and Russian localisation "paid off" | [M] [OP Game Marketing, 2024-11-28](https://opgamemarketing.substack.com/p/forging-an-indie-success-marketing) |
| Vampire Survivors (solo at first, PC, Dec 2021) | A weak free itch.io page | US$3 early access; YouTubers and streamers | Grew from obscurity to about 27,000 concurrent players | [C] [Vice, early 2022](https://www.vice.com/en/article/how-vampire-survivors-went-from-obscurity-to-27000-people-playing-at-once) |
| Secret Shuffle (2 people, mobile, 2022-23) | none described | Organic TikTok and Reels, no paid ads | About 130k installs, 2.3k purchases; best clip 6.9M views | [M] [GameDiscoverCo, 2023-02-01](https://newsletter.gamediscover.co/p/winning-at-game-discovery-on-tiktok) |
| Meteorfall: Krumit's Tale (small, mobile premium roguelite, 2020) | Play pre-registration, iOS pre-order | Apple featuring; a price cut on the older game for cross-sales | 3,289 pre-registrations; $92.3k net in about 2 months, 43 % from Android | [M] [Game Developer, 2020-11-02](https://www.gamedeveloper.com/business/ios-android-sales-deep-dive-meteorfall-krumit-s-tale-) |
| Luck be a Landlord (solo, mobile roguelite port, 2023) | Pre-registration on Play, pre-order on iOS, a blog post | Later, people searching Play for Balatro found it | No numbers published; a "minor sales spike" from Balatro searches | [C] [developer's blog, 2023](https://blog.trampolinetales.com/luck-be-a-landlord-on-mobile-facts/) |
| Tinytouchtales (solo plus freelancers, mobile card roguelites) | Community on forums and in real life | Free with ads; 15+ languages | 1.1M downloads a year across iOS and Android | [C] [Unity case study, 2025-07-18](https://unity.com/case-study/tinytouchtales) |
| Cats vs Pigs (4 people, Android, 2018) | Page work only (keywords, screenshots, video, icon) | Open beta; let's-play videos appeared unasked | 5,432 installs in 3 weeks; page-to-install over 54 % | [M] [Game Developer, 2018-08-23](https://www.gamedeveloper.com/business/google-play-open-beta-a-way-for-a-mobile-indie-to-get-thousands-of-organic-installs) |
| Battlestation: Harbinger (small, mobile, 2015) | none described | A Reddit AMA reached the front page | About 16,000 Play visitors; 1,779 units in 2 days (10 times normal); top paid rank from about #20 to about #2 | [M] [Game Developer, 2015-10-09](https://gamedeveloper.com/business/how-a-front-page-reddit-post-affected-the-sales-of-an-indie-game-) |
| Snowlings (solo, Android app, December 2026) | Product Hunt, Indie Hackers, its own site | none described | 94 installs in launch week, 85 from Play explore; the posts brought about 0 | [M] [dev.to, 2026-12-09](https://dev.to/nesimrazon/a-solo-android-game-launch-in-numbers-the-first-week-on-play-2eka) |
| Solo mobile games made with AI tools (about 13 games, 2026) | Mostly nothing | One press article | Most got tens to hundreds of downloads. Tennis Tycoon ran at about 5 times its normal daily rate after an article | [M, as told to the press] [mobilegamer.biz, 2026-11-17](https://mobilegamer.biz/are-the-new-wave-of-solo-ai-game-makers-making-any-money-no-not-really/) |
| Turkish solo developers (2025-2026) | Launch and test threads on DonanımHaber and Technopat; a tester call on Turkish Reddit | none described | Hundreds of views and 4-12 replies per thread (section 1.1 #2). One Turkish developer reported 10,000 downloads of a 2D shooter after social posts, with no channel data | [M, counters] [DonanımHaber](https://forum.donanimhaber.com/byde-kelime-oyunu-binlerce-bulmaca-sonsuz-kelime-mobil-android--162106087); [C] [R10, via the owner's report](https://www.r10.net/sorum-var/4858082-oyun-ve-uygulama-gelistirip-yayinlama.html) |

**What this shows.**
- The PC survivor-likes got their first players from a **demo + festival + streamers**, plus short clips (Megabonk). Android has no
  Next Fest. Its nearest tools are a public test, pre-registration and featuring.
- The genre is crowded:
  - On Steam it is "a really saturated market" [C,
    [How To Market A Game, 2026-05-19](https://howtomarketagame.com/2026/05/19/2026-state-of-bullet-heavens-how-vital-shell-succeeded/)].
  - In Türkiye about 90 local games came out in 2024 and more than 60 in the first half of 2025, with Vampire Survivors-style games
    among the common types [C,
    [Türk Oyun Sektörü, 2025](https://www.turkoyunsektoru.com/p/turkiye-oyun-sektoru-hyper-casual-indie)].
- Mobile cases that did nothing beyond the store page got tens to hundreds of installs. The spikes came from one outside push (an AMA,
  a featuring, an article, a clip) and fell back within days.

### 3.2 Store page (Türkiye first)

- Android is 78.43 % of mobile OS use in Türkiye (November 2026) [C, third-party measure,
  [StatCounter, read 2026-12-24](https://gs.statcounter.com/os-market-share/mobile/turkey)].
- The asset list Google wants for a game is in section 1.1 #1. For this game [G]:
  - **Video:** play on screen from the first second; the crowd breaking on the bridge (the docs/97 idea) inside the first 5 s;
    25-30 s long, since only 30 s autoplay.
  - **Screenshots:** four upright ones, each with one short Turkish line and a separate English set, since screenshots that carry text
    need one set per language [rule].
  - **Short description:** say what you do with one thumb in 80 characters, with no game names.
- Store listing experiments exist [rule], but a new game's traffic is too small to split two ways. Change one thing at a time instead,
  as in the stop rule.

### 3.3 Communities and their rules on self-promotion

Reddit refuses automated reading, so its rules below are taken from third-party summaries. Read each sidebar on the day you post.

| Place | Rule on posting your own game | Fit for us | Label, source, date |
|---|---|---|---|
| r/AndroidGaming (431k) | Self-promotion "for active redditors only": 30 days on Reddit and 50 karma; self-promotion under 10 % of activity; "no more than once per month"; put [DEV] in the title | World launch: one post a month with a clip | [C] automated summary, [Subriff, snapshot 2026-10-12](https://subriff.com/subreddit/AndroidGaming) |
| r/roguelites (123k) | Summary says "Self-promotion not allowed" (an anti-spam rule) | Unclear. Do not post until the sidebar has been read | [C] [Subriff, 2026-10-12](https://subriff.com/subreddit/roguelites) |
| r/IndieDev (459k) | Two summaries disagree: "no formal limit" versus "self-promotion not allowed" | Unclear. Read the sidebar | [C] [Subriff guide, 2026-09-29](https://subriff.com/guides/best-subreddits-for-indie-game-promotion); [Subriff, 2026-10-12](https://subriff.com/subreddit/IndieDev) |
| r/IndieGaming (532k) | One self-promotional submission every two weeks | World launch | [C] [Subriff guide, 2026-09-29](https://subriff.com/guides/best-subreddits-for-indie-game-promotion) |
| r/indiegames (343k) | Promotion must include footage; correct flair; no promoting your channels | World launch, clips | [C] same |
| r/playmygame (147k) | Every post must lead with a link to a free build | After release (the game is free) | [C] same |
| r/incremental_games (192k) | Own content "1 time per week at most", new game announcements excepted; flair required | Poor fit unless the game leans idle | [C] [Subriff, 2026-10-12](https://subriff.com/subreddit/incremental_games) |
| r/gamedev (2.07M) | "No Showcasing Projects"; link-only posts to game pages "will result in a ban"; post-mortems and analytics allowed | Only a post-mortem with numbers, after launch | [C] [Subriff, 2026-10-12](https://subriff.com/subreddit/gamedev) |
| r/TurkOyunSektoru | A solo developer gathered testers there in November 2026; rules not read | Tester call for the closed test | [M] via the owner's report, [post](https://www.reddit.com/r/TurkOyunSektoru/comments/1xr8mqq/) |
| DonanımHaber forum | Developers open threads for their own games on the "Oyun Geliştirme - Oyun Motorları" board; no moderator note on the 2025 example; rules not read | Tester call, then a release thread | [M] [thread, 2025-09-11](https://forum.donanimhaber.com/byde-kelime-oyunu-binlerce-bulmaca-sonsuz-kelime-mobil-android--162106087) |
| Technopat Sosyal | Rules page refused automated reading (403). Developers do post launch threads ([a solo roguelite on Google Play](https://www.technopat.net/sosyal/mesaj/31339389/)). A user asked whether a ban on AI tools in the Programlama board also covers promoting an app; we found no answer | Tester call; check the rules by hand first | [C] search snippets, read 2026-12-24 |
| Ekşi Sözlük | No published self-promotion rule found. The terms of use (updated 2016-01-26) forbid commercial use of content without written permission. Ads are sold separately ("nativespot"). Users complain about authors who post ad links, and broken rules can demote an author to "çaylak" | Do not promote as an author. Let players open the game's title themselves | [rule] [terms of use](https://eksisozluk.com/entry/19784395); [C] [ad page](https://eksisozluk.com/reklam), [user entry](https://eksisozluk.com/entry/58285450) |
| Turkish Discord servers (ÜNOG, Turkish Game Dev Collective, letscreateagame, Indie Games Group Türkiye) | Several have showcase channels | **Discord has been blocked in Türkiye since 2024-10-09** and was still unreachable on some ISPs on 2026-12-11. It cannot be the players' home in Türkiye. Use the Google Group the closed test needs anyway | [C] [Milli Gazete, 2026-12-14](https://www.milligazete.com.tr/discord-coktu-mu-neden-acilmiyor-14-aralik-discordda-sorun-mu-var-erisim-engeli-kalkti-mi); [ÜNOG](https://discord.com/servers/unog-oyun-gelistirici-toplulugu-287963427362832386) |

What Reddit posts bring:
- A normal decent post: "30-40 extra wishlists a day for a few days" [M, a GameDiscoverCo postmortem cited by
  [Steam Page Analyzer, 2026-09-07](https://www.steampageanalyzer.com/blog/reddit-indie-game-marketing)].
- A rare breakout: one r/gaming clip by a two-person team brought over 11,000 wishlists in 24 hours (3.2M views) [M,
  [How To Market A Game, 2022-01-10](https://howtomarketagame.com/2022/01/10/how-a-two-person-team-earned-11000-wishlists-with-one-reddit-post/)].
  Its developer had made 11 non-promotional posts before it [C, Steam Page Analyzer].
- On mobile, a front-page AMA sent about 16,000 visitors to Google Play [M, 2015, section 3.1].

### 3.4 Pre-registration

The mechanics and numbers are in section 1.1 #4. The rest is our reading [G]:
- For a personal account it cannot start before production access, so it adds 3-6 weeks after the closed test.
- It helps only when clips, threads or a news note point to it. Luck be a Landlord's developer said pre-registering "helps me out quite
  a bit in the Google algorithm" [C, [blog, 2023](https://blog.trampolinetales.com/luck-be-a-landlord-on-mobile-facts/)]; we found no
  data for this.
- The alternative after production access is **open testing**, an early-access listing anyone can join. The only measured case is from
  2018 (Cats vs Pigs: 5,432 installs in 3 weeks).

### 3.5 Press, creators and events

- **International mobile press.**
  - TouchArcade shut down in September 2024 [C,
    [Game Developer, 2024](https://gamedeveloper.com/business/toucharcade-is-shutting-down-after-16-years)].
  - Pocket Gamer, Droid Gamers and GamingonPhone still report small roguelikes opening pre-registration or launching (section 1.1 #4).
  - The effect of one article: about 5 times the normal daily rate for Tennis Tycoon [M, as told to the press,
    [mobilegamer.biz, 2026-11-17](https://mobilegamer.biz/are-the-new-wave-of-solo-ai-game-makers-making-any-money-no-not-really/)].
  - Pocket Gamer runs a "Big Indie Pitch". The London 2026 edition needs a ticket, and online editions have existed [C,
    [pocketgamer.biz](https://www.pocketgamer.biz/events/the-big-indie-pitch-mobile-edition-at-pocket-gamer-connects-digital-8-online)].
- **Turkish press.**
  - Türk Oyun Sektörü (Mobidictum) publishes a weekly "Yerli oyun bülteni" that "aims to highlight independent Turkish-made games". It
    is mostly about Steam games, and the page has no submission form [C,
    [bulletin of 2025-11-18](https://www.turkoyunsektoru.com/p/yerli-oyun-bulteni-8-14-kasim-2025)].
  - It also keeps a list of "Türk Yapımı Oyunlar 2026" [C, [link](https://mobidictum.com/tr/?p=207924)].
  - DonanımHaber covers local games and filmed the local indie stand at GİST 2024 [C,
    [DonanımHaber](https://www.donanimhaber.com/gist-2024-yerli-bagimsiz-oyun-standi--182337)].
  - We found no measured effect of any Turkish outlet, and no evidence that Oyungezer, Kayıp Rıhtım or Merlin'in Kazanı cover small
    mobile games.
- **Creators.**
  - Let's-play videos came without asking for Cats vs Pigs [M, 2018].
  - Vampire Survivors grew through YouTubers and streamers [C, 2022].
  - Cold outreach mostly fails: 150 emails got "a handful" of covers [M, 2024]; Vital Shell "barely got any responses" [M, 2026].
  - In Türkiye a DonanımHaber thread shows a small indie-focused channel with about 4,000 views in total [C,
    [thread](https://forum.donanimhaber.com/indie-oyun-kanalim-ile-tr-de-bir-ilk--126072551)].
  - "Influencers, especially genre-focused ones, beat traditional ads" [C, opinion,
    [Türk Oyun Sektörü, 2025](https://www.turkoyunsektoru.com/p/turkiye-oyun-sektoru-hyper-casual-indie)].
  - We found no numbers for Turkish gaming YouTubers.
- **Events.**
  - GİST's indie area offered free booths for developers earning under €6,000 a year; the page is undated and mentions 2022 [C,
    [gamingistanbul.com](https://www.gamingistanbul.com/en/indie-alani)].
  - The indie area has since been folded into "Indieway" [C,
    [80.lv](https://80.lv/articles/conference-for-indie-game-developers-announced-old-ways-or-indieway)].
  - GİST 2026 ran on 18-20 September 2026 [C,
    [Webrazzi, 2026-08-06](https://webrazzi.com/2026/08/06/turkiyede-50-milyon-oyuncunun-nabzi-gist-2026da-atacak/)], so the next one
    is probably in September 2027 [G].
  - Indie Games Group Türkiye held a PlaySummit at Google's Istanbul office on 2025-09-20 [C,
    [Mobidictum events](https://mobidictum.com/tr/oyun-sektoru-etkinlikleri-15-21-eylul-2025/)].

### 3.6 Numbers developers published (benchmarks)

| Number | Value | Label, source, date |
|---|---|---|
| Steam first-week sales ÷ wishlists, median, games with over 25k wishlists (Sep 2024-Sep 2025) | 0.15× (0.10× above $10) | [C] [GameDiscoverCo via GameDev Reports, 2025-11-03](https://gamedevreports.substack.com/p/gamediscoverco-the-state-of-steam). Only matters if a PC version ever comes |
| Views → wishlists for a viral PC clip | about 0.5 % (571k → 2.9k) | [M] [How To Market A Game, 2022-02-07](https://howtomarketagame.com/2022/02/07/seven-great-tips-for-marketing-your-indie-game-on-tiktok/) |
| Views → Play visitors for a free Android game's clips | about 0.005 % (1.5M → 69) | [M] via the owner's report, [Reddit](https://www.reddit.com/r/googleplayconsole/comments/1xit5o5/) |
| Play visitors → install clicks → first opens (one vertical Android survival game) | 69 → 7 → 3 | [M] via the owner's report, [Reddit](https://www.reddit.com/r/gamemarketing/comments/1vm855f/) |
| Store page → install, open beta, no marketing | over 54 % (over 77 % from external links) | [M] Cats vs Pigs, 2018 (section 3.1) |
| Listing impressions → acquisitions | about 0.9 % (15,100 → 133 in 28 days) | [M] Snowlings, 2026-12-09 (our arithmetic) |
| Pre-registration → install | about 50 % (big publisher); 8.5 % (paid traffic) | [C] Nexon 2019; [M] HN 2023-07-13 |
| Play pre-registrations, small premium roguelite | 3,289 | [M] Meteorfall, 2020 |
| Featuring | about 100k installs; a 20k/day peak for a couple of days, then about 900/day | [M] Battlestation: First Contact, 2014 |
| Reddit front page (mobile) | about 16k Play visitors; 10 times normal sales for 2 days | [M] Battlestation: Harbinger, 2015 |
| A normal Reddit post | 30-40 wishlists/day for a few days | [M] via Steam Page Analyzer, 2026-09-07 |
| First month, solo mobile game, posts and press only | about 2,000 Android + 500 iOS downloads | [M] [Game Developer, 2015-07-20](https://www.gamedeveloper.com/business/marketing-my-latest-mobile-game-postmortem-of-the-first-month) |

---

## 4. Four weeks, one hour a day

Day 1 is the day the release candidate exists and the Play account is opened (docs/59). Every item is about 60 minutes of marketing
work, on top of development. The numbers in brackets point to the five in section 1.

| Day | Item |
|---|---|
| **Week 1: before the closed test** | |
| 1 | Set up the measuring sheet: one `utm_source` per channel (`ig`, `yt`, `tt`, `dh`, `tp`, `rd`). Write the 80-character short description in Turkish and English, three versions each, and pick one [1] |
| 2 | Record 20 minutes of raw upright play on a phone. This one session feeds the store video and the first 6 clips [1][3] |
| 3 | Tester call 1: a DonanımHaber "Oyun Geliştirme" thread in Turkish. A 20-30 s clip, what the test is, how to join (Google Group), and one concrete question ("İlk boss'tan önce hangi yükseltmeyi neden seçtin?") [2] |
| 4 | Tester call 2: Technopat (check the board's rules by hand first) and r/TurkOyunSektoru. Answer every reply to Day 3 [2] |
| 5 | Clip 1: 15-25 s, the game's name on screen, Turkish text. The same file on Reels, Shorts and TikTok, with the profile links set [3] |
| 6 | Store screenshots: 4 upright (at least 1080x1920), one short line each, a Turkish and an English set. Feature graphic 1024x500 [1] |
| 7 | Store video, 25-30 s, play from the first second, on YouTube with ads off and embedding on. Check the whole listing in Turkish and English. Count opt-ins: are 15 joining? [1][2] |
| **Week 2: closed test, days 1-7** | |
| 8 | The test opens: a "what to try" note to the Google Group. Check that 15 or more opted in; if not, ask friends and university clubs [2] |
| 9 | Clip 2 [3] |
| 10 | Answer every tester and thread message. Write down the 5 most concrete pieces of feedback [2] |
| 11 | Thread update: "this is what we changed after your feedback" (DonanımHaber, Technopat) [2] |
| 12 | Clip 3 [3] |
| 13 | Read the numbers: opt-ins, the Console's pre-launch report, views per clip and platform. Apply the stop rule for forum recruiting [2][3] |
| 14 | Write the "pre-registration open" note in Turkish and English (120 words each, 4 images, the store link) for the Türk Oyun Sektörü bulletin and mobile sites. The owner sends it later [4] |
| **Week 3: closed test, days 8-14** | |
| 15 | Clip 4: repeat the kind of clip that did best so far [3] |
| 16 | Show testers two first screenshots: which one tells them what the game is? A forum poll counts as a free pre-test [1][2] |
| 17 | Clip 5 [3] |
| 18 | Groundwork for the world launch: read the r/AndroidGaming, r/IndieGaming and r/indiegames sidebars and comment helpfully without links (r/AndroidGaming wants 30 days and 50 karma) |
| 19 | Clip 6; answer replies [3] |
| 20 | Are 12 or more still opted in? Remind them. Update the log of bugs found and fixed, because the production-access request asks for it [2] |
| 21 | 14 days done: request production access. Review the week against the stop numbers [2] |
| **Week 4: waiting for production access (usually 7 days or less, docs/59), then pre-registration in Türkiye** | |
| 22 | Clip 7, ending "ön kayıt yakında" [3] |
| 23 | If launch is within 10 weeks: send Google's featuring request (game name, stage, business model, launch date) [5] |
| 24 | Prepare pre-registration: country Türkiye; no reward unless a dedicated one-time product exists, because it cannot be edited later [4] |
| 25 | Clip 8. When access arrives, switch pre-registration on in Türkiye; this starts the 90-day clock, and the plan is 3-6 weeks [4] |
| 26 | The owner sends the Day-14 note. Tell the testers and the threads that pre-registration is open, with a UTM link [4] |
| 27 | Clip 9; put the pre-registration link in every profile [3][4] |
| 28 | Review the Console with the Türkiye filter: listing visitors, pre-registration clicks, CTR against peers; views per clip. Apply all five stop rules and plan weeks 5-10 |

**After day 28 (the three months around release, in short):**
- Pre-registration runs 3-6 weeks, with 3 clips a week.
- Release day: tell the pre-registrants (Play does it), the threads and the Google Group.
- Weeks 1-2 after release: answer every store review, since the featuring request needs 3.8 or more.
- Weeks 4-8 after release: the possible featuring slot.
- The world launch: the English listing, one [DEV] post a month on r/AndroidGaming, one every two weeks on r/IndieGaming with footage,
  a note to Pocket Gamer and Droid Gamers, and a post-mortem with numbers on r/gamedev.

---

## 5. What we could not find

- A solo or tiny-team **Android survivor-like or horde roguelite that published installs by channel**. The nearest cases are PC games
  (Megabonk, Vital Shell, Brotato) and older or non-roguelite mobile games.
- **Any Turkish developer's numbers for clips** (Reels, Shorts, TikTok) **or for Turkish gaming YouTubers.** No Turkish creator data at
  all.
- The **current rule text** of Ekşi Sözlük on self-promotion, Technopat's rules page (it refused automated reading), and the real
  sidebars of r/roguelites and r/IndieDev. The third-party summaries of the last two conflict.
- A **measured result of Google Play's Indie Corner featuring** (we have only general featuring data from 2014), and whether a
  Türkiye-only launch qualifies.
- **Pre-registration conversion for a small free game with organic traffic.** We have only a big publisher (2019) and an app with paid
  traffic (2023).
- Whether Oyungezer, Kayıp Rıhtım, Merlin'in Kazanı and the like cover small mobile games, and how to reach them.
- Whether Türkiye can enter **Google Play's Indie Games Festival** in 2026. It could in 2021 [rule,
  [g.co/play/igf21](https://g.co/play/igf21)].
- How Turkish mobile players find games. The "Mobile Gamer Habits" part of the Türkiye Game Market Report 2025 could not be read
  ([page](https://www.gaminginturkey.com/en/turkiye-game-market-report-2025/)).
- What it costs to rely on Discord while it is blocked in Türkiye, that is, what share of Turkish players use a VPN.

---

## Özet

- Tanınmayan bir oyunda indirmelerin çoğu Google Play'in kendisinden geliyor. 2026'da solo bir uygulamanın ilk haftasında 94 indirmenin 85'i bu yoldan geldi.
- 1) Türkçe ve İngilizce mağaza sayfası: ilk saniyeden oynanış gösteren 25-30 saniyelik video, dikey ekran görüntüleri, 80 karakterlik kısa açıklama.
- 2) Zorunlu kapalı testi DonanımHaber, Technopat ve Türkçe Reddit'te açık çağrıyla doldur: ilk oyuncular, ilk hatalar, ilk yorumlar buradan gelir.
- 3) Haftada 3 dikey klip, aynı dosya Reels, Shorts ve TikTok'a. Tavanı yüksek ama piyango; çoğu klip 1.000 izlenmenin altında kalıyor.
- 4) Üretim izni gelince Türkiye'de 3-6 hafta ön kayıt aç ve bunu bültene haber yap. Ön kayıt yapanların kuruluma dönme oranı kaynağa göre %8 ile %50 arasında.
- 5) Google'ın bağımsız oyun öne çıkarma formu 15 dakikalık iş, ama etkisini gösteren güncel bir veri yok (en zayıf kanıt bu).
- Her birinin bırakma eşiği var. Örnek: 12 klip mağazaya 30 ziyaretçiden az getirdiyse o tür klip bırakılır.
- Discord Türkiye'de Ekim 2024'ten beri kapalı, oyuncu topluluğu orada kurulamaz. Ekşi'de kendi oyununu yazar olarak tanıtmak riskli.
- Reddit ve yabancı basın dünya çıkışının işi. Türk YouTuber'lara ve Türk basınının etkisine dair hiçbir sayı bulamadık.
