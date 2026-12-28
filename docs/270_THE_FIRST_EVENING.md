# 270 - The first evening (2026-12-28)

LIST-8 task 142. Five thousand phones open the game for the first time within two hours, half of them on a bad net. What breaks first?
Tool: `Server/tools/Load`, `evening` (`EveningRun.cs`): the real host in one process on 127.0.0.1, one core, a file database, the game's own client.
A phone asks for an account, a session, sends its defence and fights five times. The bad half waits 800 ms and loses one call in ten, there or back.
They come as an evening does, few at first, most in the middle. The clock runs 60 or 240 times as fast and the limits with it. No real net, phone or person.

**What breaks first is not the machine. It is the limit on new accounts of one address**, and it hits whoever shares an address: a class, a dormitory, a
café, and the customers of a mobile carrier.

## 1. The machine holds

All 5,000 with an address for every three phones: 100 of 100 are in, 77,000 calls, none turned away. Sixty times as fast on one core that is about 640
calls a second in the middle and half a second for the slowest of a hundred; the evening itself needs eleven a second, seventeen in its thickest part. In a second run, on a computer busy with other work, the same
sixty-fold evening brought 2,052 answers "busy" (503) and half the calls took over 3 s: all phones still got in, and 5 of 5,000 did not end their fights. So the
ceiling of one core is near sixty evenings at once.

## 2. The curve

60 of 100 phones on mobile data behind so many carriers' addresses, the others with an address of their own at home:

| Phones behind one address | In at last, as it was | With the mend |
|---|---|---|
| 3 | 100 % | 100 % |
| 10 | 99.7 | 100 |
| 20 | 93.1 | 100 |
| 30 | 79.4 | 100 |
| 50 | 64.2 | 94.5 |
| 100 | 52.5 | 69.4 |
| 200 | 46.6 | 55.3 |
| **all 5,000 behind one** (the proxy in front not listed in `Server__TrustedProxies`) | **0.4** | 1.0 |

One address alone, all within half an hour:

| Phones | In, as it was | With the mend |
|---|---|---|
| 20 (a class) | 50 % | **100 %** |
| 40 | 25 | 82.5 |
| 100 (a dormitory) | 10 | 34 |
| 300 | 2.3 | 10.7 |

As it was: ten accounts an hour for an address, all in one block. The eleventh phone of a class was sent away for *up to an hour*, and the game can only
say "no connection": the client waits no more than eight seconds (`MaxDelay`).

**How many phones share an address?** Nobody outside a carrier knows it for ours. A study of 2016 found that more than 90 of 100 mobile networks which
share addresses do so for all; Cloudflare wrote on 2025-10-29 that one address "may represent hundreds or even thousands of users" and that such
addresses are limited three times as often as others. In Turkey 21 of 100 connections had IPv6 in 2026 (Internet Society), where each phone has an address of its
own, but shares its /48's budget with the carrier's others (section 4). So the lower half of the first table is the likely one for who comes over mobile data without IPv6.

## 3. The mend

`Limits.cs`: the budget of an address is a **bucket**: 30 accounts at once (`AccountsPerAddressAtOnce`, new), and one more every six minutes
(`AccountsPerAddressPerHour`, 10 as before). The /48 of an IPv6 network has its 150 an hour the same way: 150 at once and
150 more as each hour passes, so 300 in the first hour where it was 150.

- A class comes in at once. **The next one waits up to six minutes, and each one after him six more**: the hundredth phone of a dormitory gets its account seven
  hours later, or at home. The refusal names six minutes to all of them (`Retry-After`), however many stand before them.
- **Whoever makes accounts in bulk gains thirty, once**: at worst 270 a day from an address instead of 240. The budgets are kept in the server's memory (they were
  before), so each restart gives thirty anew. `THREATS.md` T3 and T36 say so.
- Three tests: a class of thirty gets in and the thirty-first is told a wait of minutes; a place comes free as the hour passes, not at its end; one place, not all
  thirty. The third came later: a reader found that thirty every six minutes, 7,200 a day, would have passed the first two.

The number 30 is a choice, not a finding: a class. It stands in the server's settings and can be changed without a new build.

## 4. What breaks next

1. **The bell.** Thirty phones behind one address that all begin within one minute: 25 are in at the first press, all 30 after five minutes. Then it is the
   sessions that end (`SessionsPerAddress`, 20 a minute), and with every phone fighting at once the address's 300 calls a minute: 84 calls were turned away and 11 of the
   30 did not finish their five fights. Those windows are a minute long, but a wait of up to sixty seconds is longer than the eight the client is ready to wait, so the game
   says "no connection" at once. Either the client waits out a minute with a word on the screen, or these two become buckets too. Not done: a fight an hour later costs nobody anything.
2. **Accounts nobody holds.** 142 of the 5,000 asked, the server made the account, and the answer was lost on the way. The phone asks again and gets another one.
   Each spends the address's budget too. They go after 90 days (T36). A key of the phone's own with the first call, as every later call has one, would end it: a
   change of the contract, to be made before the first phone is out (task 144).
3. **An IPv6 carrier.** Its phones have addresses of their own and one /48 budget between them, if the carrier gives them out of one /48. By the code, 3,000 such phones in the
   two hours would get about 450 accounts, 15 of 100. The tool's phones have IPv4 only, so this is reckoned, not measured, and how many /48s a carrier uses for its phones
   I do not know. `AccountsPerNetworkPerHour` is a setting; the first evening's `rate_limited` count is the sign.
4. **A proxy that is not listed** puts all players behind one address: 1 of 100 gets in. `Server/deploy` lists it; whoever sets it up by hand can forget it. A line in the
   server's log ("a forwarded address came from an unlisted neighbour") would show it in the first minute. Proposed, not built.
5. For the carriers' hundreds an address no number is right: 200 at once would let one in the bulk trade make 200. What is right there is another proof than the
   address (Google's word that the phone is a real one). Not needed before there are such crowds. The operators' numbers count all calls turned away together
   (`rate_limited`); a count of accounts alone would tell when.

## 5. What was not done

- No net but this computer's: no TLS, no distance, no real carrier. A lost call is a whole call here.
- The first column was measured with the old limit and the same tool; the first form of the tool filled the bucket anew at each hour and flattered the
  mend, so the second column is of its second form.
- IPv6 was not measured (section 4).
- The main game does not ask for an account by itself yet; this page is about the evening on which it does.

## Sources, read 2026-12-28

- Cloudflare, "One IP address, many users", 2025-10-29: https://blog.cloudflare.com/detecting-cgn-to-reduce-collateral-damage/
- "A Multi-perspective Analysis of Carrier-Grade NAT Deployment", 2016: https://arxiv.org/pdf/1605.05606
- Internet Society Pulse, Turkey: https://pulse.internetsociety.org/en/reports/TR/

## Özet

- İki saatte 5.000 telefon, yarısı kötü bağlantıda. **Sunucu makinesi dayanıyor**: tek çekirdek bu akşamın yaklaşık altmış katını taşıyor.
- **İlk kırılan yer, bir adresten açılabilecek hesap sayısı.** Sınır saatte 10 idi: 20 kişilik bir sınıfın yarısı kapıda kalıyor, bir saat bekletiliyordu.
- Aynı şey mobil operatörlerde de olur, çünkü yüzlerce telefon tek adresten çıkar.
- **Onarım:** bir adres aynı anda 30 hesap açabilir, sonra altı dakikada bir tane daha. 20-30 kişilik sınıfın tamamı giriyor; sonrakiler altışar dakika arayla. Toplu hesap açan biri günde 240 yerine en çok 270 açabilir.
- Hâlâ açık: aynı adreste 100 ve üstü telefon (yüzde 69 giriyor), IPv6 kullanan operatörler (ölçülmedi) ve cevabı yolda kaybolan 142 boş hesap.
- Sunucuyu elle kuran kişi öndeki vekil sunucuyu ayara yazmazsa 100 kişiden 1'i girebilir; bunun için bir uyarı satırı önerildi.
