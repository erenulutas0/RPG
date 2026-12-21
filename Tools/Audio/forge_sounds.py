"""Cryptforge's effects, forged from nothing: python Tools/Audio/forge_sounds.py [name ...]

Writes 44.1 kHz mono 16-bit WAVs (the ambients at 22.05 kHz) and their Unity .meta files into
Assets/_Project/Resources/Sound. The same seed gives the same bytes. docs/85_SOUND.md says what each is for; the levels
they play at are the game's (Scripts/Sound/SoundBook.cs), the files of a category are equally loud.
"""
import hashlib
import os
import sys
import wave

import numpy as np

from synth import *

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', '_Project', 'Resources', 'Sound')

# Every file's loudness by category (synth.loudness), dB: hot enough for 16 bits, with room for the attacks.
CROWD, REWARD, HERO, DANGER, UI = -17, -17, -15, -13.5, -17
AMBIENT = -24
AMBIENT_RATE = 22050

SOUNDS = {}


def sound(category, variants=1, seconds=None, tail=None):
    """seconds: the exact length of a tell (its telegraph's)."""
    def add(make):
        SOUNDS[make.__name__] = (make, category, variants, seconds, tail)
        return make
    return add


# ---- The crowd: short, bright, out of the band the tells speak in (500-1500 Hz) ------------------------------------

@sound(CROWD, 4)
def hit_blade(r):
    pitch = r.uniform(2300, 3000)
    return layer((band(.05, 3200, 9000, r) * fall(.05, .010, .0004), 1.5),
                 (modes(pitch, BAR, .16, .035, r, .55), .35),
                 (tone(glide(.07, 330, 170, .015)) * fall(.07, .018), .55))


@sound(CROWD, 3)
def hit_heavy(r):
    low = r.uniform(.9, 1.1)
    return layer((drive(tone(glide(.16, 330 * low, 120 * low, .022)) * fall(.16, .030), 2.2), .42),
                 (band(.09, 1700, 5200, r) * fall(.09, .018, .0005), 1.6),
                 (grains(.16, 7, 2200, 5200, .006, r, [(0, 1), (.16, .1)]), .3))


@sound(CROWD, 3)
def hit_ember(r):
    n = .20
    return layer((swept(band(n, 700, 9000, r), curve(n, [(0, 6500), (.05, 3600), (n, 1700)]), .8) * fall(n, .038, .003), 1.6),
                 (grains(n, 14, 3000, 8000, .004, r, [(0, 1), (n, .15)]), .4),
                 (tone(glide(.09, 420, 210, .02)) * fall(.09, .02), .4))


@sound(CROWD, 3)
def crit(r):
    ring = note('A6') * (1 + r.uniform(-.01, .01))
    return layer((band(.05, 2600, 10000, r) * fall(.05, .012, .0004), 1.6),
                 (modes(ring, (1, 1.5, 2.756, 4.1), .34, .085, r, .62), .55),
                 (drive(tone(glide(.12, 420, 130, .02)) * fall(.12, .03), 2), .7))


@sound(CROWD, 4)
def kill(r):
    n = .20
    k = r.uniform(.88, 1.14)
    return layer((swept(band(n, 500, 7000, r), curve(n, [(0, 5200 * k), (.07, 2300), (n, 900)]), 1.1) * fall(n, .034, .001), 1.5),
                 (tone(glide(.12, 620 * k, 190 * k, .03)) * fall(.12, .03), .5),
                 (grains(n, 12, 1800, 5000, .005, r, [(0, .4), (.05, 1), (n, .1)]), .4))


@sound(CROWD, 3)
def kill_burst(r):
    n = .42
    return layer((drive(tone(glide(.3, 260, 62, .05)) * fall(.3, .075), 2.5), .9),
                 (swept(band(n, 400, 9000, r), curve(n, [(0, 7000), (.1, 2600), (n, 800)]), .9) * fall(n, .07, .001), 1.6),
                 (grains(n, 30, 1500, 6000, .006, r, [(0, .5), (.06, 1), (n, .1)]), .5))


# ---- Rewards: small bells and glass over the crowd, D major pentatonic so a streak climbs like a tune --------------

@sound(REWARD, 2)
def coin(r):
    d = note('D6')
    return layer((modes(d, (1, 2.32, 3.91, 5.75), .30, .075, r, .72, .35, .002), .8),
                 (modes(d * 2, (1, 2.32), .22, .05, r, .5, .4, .002), .35, .028),
                 (band(.012, 5000, 11000, r) * fall(.012, .003, .0003), .7))


@sound(REWARD, 2)
def shard(r):
    a = note('A6')
    rise = 1 + .045 * (1 - np.exp(-time(.26) / .012))
    glass = np.sin(TAU * np.cumsum(a * rise) / SR + 1.1 * np.exp(-time(.26) / .02) * np.sin(TAU * a * 3.5 * time(.26)))
    return layer((glass * fall(.26, .055, .0015), .8), (modes(a * 1.5, GLASS[:2], .2, .035, r, .4), .2),
                 (band(.03, 6000, 12000, r) * fall(.03, .008, .001), .25))


@sound(REWARD)
def chest(r):
    knock = drive(tone(glide(.12, 300, 150, .02)) * fall(.12, .035), 2)
    spill = [(modes(note(p) * r.uniform(.995, 1.005), (1, 2.32, 3.91), .3, .08, r, .65, .4), .34, .20 + .055 * i)
             for i, p in enumerate(('D6', 'F#6', 'A5', 'B6', 'D6', 'A6', 'E6', 'D7'))]
    return hall(layer((knock, .9), (band(.05, 900, 3800, r) * fall(.05, .012), .9), (knock, .6, .11),
                      (band(.05, 1400, 5000, r) * fall(.05, .010), .7, .11), *spill,
                      (band(.6, 6000, 12000, r) * curve(.6, [(0, 0), (.12, 1), (.6, 0)]) ** 2, .16, .18)), .20, .6, r)


@sound(REWARD, tail=.15)
def level_up(r):
    climb = [(modes(note(p), BELL[1:], 1.2, .34, r, .55, .7, .001), .42, .085 * i) for i, p in enumerate(('D5', 'A5', 'D6', 'F#6'))]
    return hall(layer((modes(1050, BLOCK, .5, .12, r, .7), .55), (band(.04, 2500, 9000, r) * fall(.04, .01), .8), *climb,
                      (tone(curve(.9, [(0, note('D4')), (.9, note('D4'))])) * curve(.9, [(0, 0), (.25, 1), (.9, 0)]), .25),
                      (band(1.1, 5000, 12000, r) * curve(1.1, [(0, 0), (.35, 1), (1.1, 0)]) ** 2, .14)), .3, 1.1, r)


@sound(REWARD)
def card_pick(r):
    return hall(layer((drive(tone(glide(.12, 280, 120, .02)) * fall(.12, .035), 2), .8),
                      (band(.04, 1600, 6000, r) * fall(.04, .010, .0005), 1.1),
                      (modes(note('D5'), BELL[1:7], .7, .2, r, .55), .5, .02),
                      (modes(note('A5'), BELL[1:5], .6, .16, r, .5), .3, .05)), .18, .5, r)


@sound(REWARD)
def new_weapon(r):
    draw = swept(band(.34, 1200, 12000, r), curve(.34, [(0, 1800), (.34, 8500)]), 2.2, 'band') * curve(.34, [(0, 0), (.28, 1), (.34, 0)])
    return hall(layer((draw, 1.4), (modes(1420, BAR, 1.1, .34, r, .75, .5), .45, .29),
                      (band(.05, 2500, 9000, r) * fall(.05, .012), 1.1, .29), (modes(note('D5'), BLOCK, .7, .2, r, .6), .45, .29)),
                .22, .7, r)


@sound(REWARD, tail=.2)
def gate_open(r):
    n = 1.25
    grind = band(n, 420, 2800, r) * (.55 + .45 * np.sin(TAU * np.cumsum(curve(n, [(0, 11), (n, 19)])) / SR)) * curve(n, [(0, 0), (.08, 1), (1.1, .8), (n, 0)])
    links = [(modes(r.uniform(1500, 2400), BAR[:3], .16, .03, r, .6), .28, .1 + .095 * i + r.uniform(0, .02)) for i in range(11)]
    boom = drive(tone(glide(.6, 190, 62, .06)) * fall(.6, .15), 3)
    return hall(layer((grind, 1.1), *links, (boom, .5, n - .03), (band(.16, 600, 3400, r) * fall(.16, .045), 1.5, n - .03),
                      (modes(note('D5'), BELL[1:6], 1.1, .32, r, .5), .32, n + .02), (modes(note('A5'), BELL[1:5], 1, .28, r, .5), .25, n + .12)),
                .3, .9, r)


# ---- The hero --------------------------------------------------------------------------------------------------------

@sound(HERO)
def skill_ready(r):
    return hall(layer((modes(note('A5'), BELL[1:5], .4, .10, r, .4), .5), (modes(note('D6'), BELL[1:5], .5, .14, r, .4), .6, .075)),
                .2, .4, r)


@sound(HERO, 3)
def hero_hurt(r):
    k = r.uniform(.94, 1.07)
    return layer((drive(tone(glide(.26, 420 * k, 120 * k, .03)) * fall(.26, .045), 3), .6),
                 (modes(640 * k, BLOCK[:5], .24, .05, r, .75), .7),
                 (band(.12, 600, 3400, r) * fall(.12, .028, .001), 1.7))


@sound(HERO, tail=.1)
def low_health(r):
    beat = layer((drive(tone(glide(.24, 190, 70, .035)) * fall(.24, .05, .004), 4), .6), (modes(560, (1, 1.6, 2.3), .12, .022, r, .8), .7))
    warn = modes(note('D5'), (1, 1.0595, 2), .8, .22, r, .8, .5, .001)
    return hall(layer((beat, 1), (beat, .8, .20), (warn, .6, .03), (beat, .9, .72), (beat, .7, .92), (warn, .5, .75)), .15, .5, r)


@sound(HERO)
def cast_burst(r):  # Vanguard: Forge Burst
    n = .7
    return hall(layer((drive(tone(glide(.5, 300, 58, .06)) * fall(.5, .13), 3), 1),
                      (swept(band(n, 200, 9000, r), curve(n, [(0, 8000), (.18, 2400), (n, 500)]), .9) * fall(n, .13, .002), 1.7),
                      (modes(620, BLOCK, .6, .15, r, .75), .5)), .2, .6, r)


@sound(HERO)
def cast_guard(r):  # Vanguard: Iron Resolve; Bastion: Molten Guard
    n = .75
    hum = tone(note('D3'), n, 'saw')
    return hall(layer((modes(560, BLOCK, n, .22, r, .8), .7), (band(.05, 1500, 6000, r) * fall(.05, .012), 1.1),
                      (swept(hum, curve(n, [(0, 400), (.2, 1700), (n, 300)]), 1.6) * curve(n, [(0, 0), (.12, 1), (n, 0)]), .7)), .2, .5, r)


@sound(HERO)
def cast_rush(r):  # Vanguard: Shield Rush
    n = .42
    return layer((swept(band(n, 200, 9000, r), curve(n, [(0, 700), (.16, 4200), (n, 900)]), 1.6, 'band') * curve(n, [(0, 0), (.14, 1), (n, 0)]), 2.6),
                 (swept(band(n, 1500, 8000, r), curve(n, [(0, 2000), (n, 5200)]), 5, 'band') * curve(n, [(0, 0), (.05, 1), (.3, .5), (n, 0)]), .6),
                 (drive(tone(glide(.2, 260, 90, .04)) * fall(.2, .05), 2), .7))


@sound(HERO)
def cast_vent(r):  # Cinder Arcanist: Crucible Vent
    n = .8
    return hall(layer((swept(band(n, 300, 10000, r), curve(n, [(0, 1200), (.09, 7000), (n, 900)]), 1.0) * curve(n, [(0, 0), (.05, 1), (.2, .6), (n, 0)]), 2),
                      (drive(tone(curve(n, [(0, 130), (.09, 330), (.4, 90), (n, 60)])) * curve(n, [(0, 0), (.06, 1), (n, 0)]) ** 1.5, 2.5), .8),
                      (grains(n, 60, 2200, 8000, .005, r, [(0, .2), (.1, 1), (n, .1)]), .6)), .2, .5, r)


@sound(HERO)
def cast_sigil(r):  # Cinder Arcanist: Flame Sigil
    n = .8
    turn = curve(n, [(0, 900), (.35, 3200), (n, 1500)])
    return hall(layer((swept(band(n, 500, 10000, r), turn, 5, 'band') * curve(n, [(0, 0), (.1, 1), (.4, .7), (n, 0)]), 1.7),
                      (fm(note('D5'), 1.41, 2.2 * np.exp(-time(n) / .2), n) * curve(n, [(0, 0), (.3, .35), (.36, 1), (n, 0)]), .5),
                      (modes(note('A5'), BELL[1:6], .5, .16, r, .5), .4, .34)), .25, .6, r)


@sound(HERO)
def cast_ward(r):  # Cinder Arcanist: Cinder Ward
    n = .85
    swell = curve(n, [(0, 0), (.16, 1), (.4, .7), (n, 0)])
    chord = sum(tone(note(p) * d, n, 'saw') for p in ('D4', 'A4', 'D5') for d in (.997, 1.003))
    return hall(layer((swept(chord, curve(n, [(0, 500), (.2, 2800), (n, 600)]), .9) * swell, .5),
                      (modes(note('F#5'), BELL[1:5], .6, .2, r, .4), .3, .1), (band(n, 3000, 9000, r) * swell ** 2, .25)), .3, .6, r)


@sound(HERO)
def cast_dash(r):  # Riftblade: Phase Dash
    n = .32
    return layer((swept(band(n, 500, 12000, r), curve(n, [(0, 1200), (.1, 7500), (n, 2200)]), 2.4, 'band') * curve(n, [(0, 0), (.06, 1), (n, 0)]) ** 1.3, 2.4),
                 (tone(curve(n, [(0, 500), (.1, 1900), (n, 1100)])) * curve(n, [(0, 0), (.05, 1), (n, 0)]) ** 2, .45))


@sound(HERO)
def cast_flurry(r):  # Riftblade: Quicksilver Flurry
    cuts = [(layer((band(.05, 3000, 10000, r) * fall(.05, .010), 1.3), (modes(1750 * 1.06 ** i, BAR, .16, .04, r, .6), .5)), .6 + .08 * i, .062 * i) for i in range(6)]
    return hall(layer(*cuts, (modes(note('D6'), BAR[:3], .4, .12, r, .5), .5, .372)), .15, .4, r)


@sound(HERO)
def cast_riposte(r):  # Riftblade: Mirror Riposte
    glass = modes(note('A5'), GLASS, .4, .12, r, .7, .4)
    return hall(layer((turned(glass)[-int(.24 * SR):], .7), (glass, .8, .24), (modes(note('E6'), GLASS[:3], .5, .16, r, .6), .5, .24),
                      (band(.04, 3500, 10000, r) * fall(.04, .008), .9, .24)), .25, .5, r)


@sound(HERO)
def cast_overclock(r):  # Voltwright: Overclock
    n = .75
    spin = curve(n, [(0, 90), (.55, 520), (n, 560)])
    ticks = np.maximum(0, tone(curve(n, [(0, 9), (.55, 42), (n, 44)]), shape='sine')) ** 12
    return hall(layer((swept(tone(spin, shape='saw'), curve(n, [(0, 600), (.55, 4200), (n, 1200)]), 1.4) * curve(n, [(0, 0), (.1, .7), (.55, 1), (n, 0)]), .8),
                      (band(n, 1800, 6500, r) * ticks * curve(n, [(0, 1), (.6, 1), (n, 0)]), 1.5)), .15, .4, r)


@sound(HERO)
def cast_barrage(r):  # Voltwright: Ember Barrage
    shells = []
    for i in range(4):
        shells += [(drive(tone(glide(.28, 420 - 30 * i, 90, .03)) * fall(.28, .05), 3), .5, .10 * i + r.uniform(0, .012)),
                   (band(.18, 700, 5500, r) * fall(.18, .045, .001), 1.7, .10 * i + r.uniform(0, .012))]
    return hall(layer(*shells), .2, .5, r)


@sound(HERO)
def cast_anchor(r):  # Voltwright: Coil Anchor
    n = .8
    buzz = tone(note('D3'), n, 'square') * (.6 + .4 * np.sign(tone(27, n)))
    return hall(layer((drive(tone(glide(.2, 400, 110, .025)) * fall(.2, .035), 3), .5), (modes(700, BAR, .4, .09, r, .7), .7),
                      (swept(buzz, curve(n, [(0, 900), (.2, 3400), (n, 700)]), 1.8) * curve(n, [(0, 0), (.06, 0), (.12, 1), (n, 0)]), .9),
                      (grains(n, 45, 3500, 10000, .002, r, [(0, .1), (.1, 1), (n, .2)]), .6)), .15, .4, r)


@sound(HERO)
def cast_groundbreak(r):  # Bastion: Groundbreak
    n = .9
    return hall(layer((drive(tone(glide(n, 260, 45, .06)) * fall(n, .17), 4), 1.1),
                      (swept(band(n, 200, 6000, r), curve(n, [(0, 5200), (.2, 1500), (n, 400)]), .9) * fall(n, .12, .002), 1.8),
                      (grains(n, 70, 700, 3200, .008, r, [(0, .3), (.08, 1), (.4, .3), (n, .05)]), .7)), .2, .6, r)


@sound(HERO)
def cast_halo(r):  # Bastion: Halo Cast
    n = .8
    spin = .55 + .45 * np.sin(TAU * np.cumsum(curve(n, [(0, 17), (n, 9)])) / SR)
    return hall(layer((modes(980, BAR, n, .3, r, .7, .4) * spin, .8), (modes(note('D5'), BLOCK[:5], n, .25, r, .7) * spin, .5),
                      (swept(band(n, 800, 9000, r), curve(n, [(0, 1500), (.15, 5500), (n, 1800)]), 2, 'band') * spin * fall(n, .22, .03), 1.1)), .2, .5, r)


@sound(HERO)
def cast_flare(r):  # Beaconkeeper: Signal Flare
    n = .5
    up = tone(curve(n, [(0, 620), (.38, 2100), (n, 2200)])) * curve(n, [(0, 0), (.04, .8), (.38, .5), (.42, 0), (n, 0)])
    open_ = layer((band(.4, 1200, 9000, r) * fall(.4, .08, .002), 1.4), (modes(note('D6'), BELL[1:6], .7, .2, r, .55), .6),
                  (drive(tone(glide(.2, 300, 100, .03)) * fall(.2, .05), 2), .6))
    return hall(layer((up, .55), (band(n, 2500, 9000, r) * curve(n, [(0, 1), (.1, .4), (.4, .2), (n, 0)]), .6), (open_, 1, .40)), .25, .6, r)


@sound(HERO)
def cast_volley(r):  # Beaconkeeper: Piercing Volley
    n = .5
    return hall(layer((modes(330, (1, 2.01, 3.03, 4.08), .3, .07, r, .8, .4), .8), (band(.03, 1500, 7000, r) * fall(.03, .006), 1.3),
                      (swept(band(n, 800, 12000, r), curve(n, [(0, 7500), (n, 2200)]), 4, 'band') * fall(n, .13, .01), 1.4, .01),
                      (tone(curve(n, [(0, 2500), (n, 1250)])) * fall(n, .1, .02), .3, .01)), .15, .4, r)


@sound(HERO)
def cast_scatter(r):  # Beaconkeeper: Scatter Shot
    shots = []
    for i in range(6):
        k = r.uniform(.85, 1.25)
        shots += [(modes(360 * k, (1, 2.01, 3.03), .2, .05, r, .75, .4), .55, .035 * i),
                  (swept(band(.2, 1500, 11000, r), curve(.2, [(0, 7000 * k), (.2, 2500)]), 3, 'band') * fall(.2, .05, .004), .9, .035 * i)]
    return hall(layer(*shots), .15, .4, r)


# ---- Danger: every tell lasts its telegraph and climbs to the blow; the blow answers it ----------------------------

@sound(DANGER, seconds=1.1, tail=.03)
def tell_warden(r):  # the hammer goes up: strained iron and a chain ratchet quickening to the slam
    n = 1.1
    rise = curve(n, [(0, .15), (.8, .85), (1.02, 1), (1.07, .2), (n, 0)])
    pitch = curve(n, [(0, note('D4')), (.5, note('F4')), (n, note('A4'))])
    strain = sum(tone(pitch * d, shape='saw') for d in (.992, 1, 1.009))
    beats = [0, .24, .43, .58, .70, .79, .86, .92, .97]
    pawls = [(layer((modes(980, BLOCK, .1, .028, r, .75), .8), (band(.02, 1500, 5000, r) * fall(.02, .005), .9)), .45 + .06 * i, b) for i, b in enumerate(beats)]
    return layer((swept(strain, curve(n, [(0, 700), (n, 2400)]), 2.4) * rise, .55), *pawls)


@sound(DANGER, seconds=1.7, tail=.03)
def tell_regent(r):  # the mirror gathers light: bowed glass, its shiver quickening
    n = 1.7
    rise = curve(n, [(0, .1), (1.3, .85), (1.62, 1), (1.67, .2), (n, 0)])
    shiver = .62 + .38 * np.sin(TAU * np.cumsum(curve(n, [(0, 4), (n, 17)])) / SR)
    bowed = sum(tone(curve(n, [(0, note(p) * .97), (n, note(p) * 1.06)]), phase=i) * g for i, (p, g) in
                enumerate((('A4', .7), ('E5', .9), ('Bb5', .8), ('E6', .4), ('Bb6', .2))))
    glints = [(modes(note('E6') * 1.03 ** i, GLASS[:3], .3, .07, r, .6), .3, 1.6 * (i / 7) ** .75) for i in range(7)]
    return layer((bowed * shiver * rise, .5), (band(n, 2500, 7000, r) * shiver * rise ** 2, .22), *glints)


@sound(DANGER, seconds=1.2, tail=.03)
def tell_myrr(r):  # roots pushing through stone: wood creaking closer and closer
    n = 1.2
    rise = curve(n, [(0, .25), (.9, .9), (1.12, 1), (1.16, .2), (n, 0)])
    # A creak is a stick-slip: a rough low pulse train ringing in the wood.
    pulse = np.maximum(0, tone(curve(n, [(0, 24), (.6, 46), (n, 105)]) * (1 + .06 * band(n, 2, 14, r) / .3), shape='sine')) ** 8
    wood = layer((swept(pulse, curve(n, [(0, 520), (n, 980)]), 9, 'band'), 1), (swept(pulse, curve(n, [(0, 1250), (n, 1900)]), 8, 'band'), .7))
    knocks = [(modes(r.uniform(560, 720), (1, 2.4, 4.1), .12, .025, r, .6), .35 + .6 * b, b) for b in (.02, .36, .62, .82, .95, 1.04)]
    return layer((wood * rise, 1.4), (tone(curve(n, [(0, note('D4')), (n, note('F4'))]), shape='saw') * rise, .20), *knocks)


@sound(DANGER, seconds=1.2, tail=.03)
def tell_astronomer(r):  # the lens finds its focus: two tones sliding onto one another
    n = 1.2
    rise = curve(n, [(0, .2), (.9, .85), (1.13, 1), (1.17, .2), (n, 0)])
    up = curve(n, [(0, 560), (n, 1180)])
    apart = curve(n, [(0, 1.12), (1.1, 1.0), (n, 1.0)])
    cogs = [(modes(2100, BAR[:2], .05, .012, r, .6), .35, .1 * i) for i in range(11)]
    return layer((tone(up) * rise, .5), (tone(up * apart) * rise, .5), (tone(up * 2 * apart) * rise ** 2, .22),
                 (band(n, 3000, 8000, r) * rise ** 3, .25), *cogs)


@sound(DANGER, seconds=1.1, tail=.03)
def tell_nine(r):  # the downbeat: a reed chord leaning in, two taps of the baton
    n = 1.1
    rise = curve(n, [(0, .3), (.75, .9), (1.03, 1), (1.07, .2), (n, 0)])
    reed = sum(tone(note(p) * curve(n, [(0, .985), (n, 1.0)]) * d, shape='square') for p in ('D4', 'Ab4', 'D5') for d in (.997, 1.004))
    tap = layer((modes(1250, (1, 2.6), .08, .016, r, .6), 1), (band(.015, 2000, 7000, r) * fall(.015, .004), .8))
    return layer((swept(reed, curve(n, [(0, 800), (n, 2600)]), 1.6) * rise, .34), (tap, .8), (tap, .9, .55), (tap, .6, .825))


@sound(DANGER, seconds=2.0, tail=.03)
def tell_bell(r):  # the floor's great bell draws back: its own ring, run backwards into the toll
    return _breath(2.0, r)


@sound(DANGER, seconds=2.5, tail=.03)
def tell_nine_breath(r):  # the same, two beats long, with his organ taking its breath
    n = 2.5
    air = swept(sum(tone(note(p), n, 'square') for p in ('D4', 'A4', 'Eb5')), curve(n, [(0, 400), (n, 2600)]), 1.4)
    return layer((_breath(n, r), 1), (air * curve(n, [(0, 0), (2.2, .9), (2.43, 1), (2.47, .2), (n, 0)]), .16))


def _breath(n, r):
    ring = layer((modes(note('D4'), BELL[1:], n, n * .28, r, .85, .45, .001), .7), (modes(note('D5'), BELL[1:7], n, n * .28, r, .7, .45, .001), .8))
    swing = .7 + .3 * np.sin(TAU * np.cumsum(curve(n, [(0, 1.5), (n, 7)])) / SR)
    # A soft stroke first: the ear is told as the eye is, not when the swell has grown.
    return layer((modes(note('A5'), BELL[1:6], .6, .14, r, .6), .55),
                 (turned(ring) * swing * curve(n, [(0, .5), (n - .06, 1), (n, 0)]), 1),
                 (swept(band(n, 300, 5000, r), curve(n, [(0, 500), (n, 3000)]), 1.5, 'band') * curve(n, [(0, 0), (n - .06, 1), (n, 0)]) ** 2, .5))


@sound(DANGER, seconds=2.0, tail=.1)
def tell_ash(r):  # the ash tide: a wind with a low horn in it
    n = 2.0
    rise = curve(n, [(0, 0), (.10, .45), (1.6, 1), (n, 0)])
    horn = tone(note('D4') * curve(n, [(0, .94), (.7, 1), (n, 1)]), shape='saw') + tone(note('A4') * curve(n, [(0, .94), (.7, 1), (n, 1.003)]), shape='saw')
    return layer((swept(band(n, 200, 7000, r), curve(n, [(0, 500), (1.5, 2200), (n, 900)]), 2.4, 'band') * rise, 1.9),
                 (swept(horn, curve(n, [(0, 400), (1.4, 1800), (n, 600)]), 1.2) * rise, .5))


@sound(DANGER, seconds=1.5, tail=.03)
def tell_pit(r):  # the pit warns: slag bubbles rising faster and higher
    n = 1.5
    bubbles = []
    at = 0.0
    while at < 1.4:
        k = at / n
        d = r.uniform(.07, .10)
        f = r.uniform(330, 460) * (1 + .9 * k)
        bubbles.append((tone(curve(d, [(0, f), (d, f * 1.9)])) * curve(d, [(0, 0), (.012, 1), (d, 0)]), .5 + .5 * k, at))
        at += .20 - .15 * k
    rise = curve(n, [(0, .15), (1.4, 1), (1.46, .2), (n, 0)])
    return layer(*bubbles, (drive(tone(curve(n, [(0, 90), (n, 210)]), shape='saw') * rise, 2), .35),
                 (swept(band(n, 200, 6000, r), curve(n, [(0, 400), (n, 2600)]), 1.4) * rise ** 2, .9))


@sound(DANGER, tail=.1)
def slam_warden(r):
    n = .9
    return hall(layer((drive(tone(glide(n, 300, 52, .05)) * fall(n, .18), 4), 1.2), (modes(410, BLOCK, n, .2, r, .8), .8),
                      (band(.25, 500, 5000, r) * fall(.25, .05, .001), 1.8), (grains(n, 45, 800, 3000, .008, r, [(0, .2), (.08, 1), (n, .05)]), .6)),
                .25, .8, r)


@sound(DANGER, tail=.08)
def slam_regent(r):
    n = .8
    panes = [(modes(r.uniform(1100, 3200), GLASS, .3, .06, r, .7, .4), .5, abs(r.normal(0, .07))) for _ in range(12)]
    return hall(layer((drive(tone(glide(.3, 340, 90, .04)) * fall(.3, .07), 3), .9), (band(.2, 1800, 11000, r) * fall(.2, .04, .0008), 1.5), *panes,
                      (grains(n, 60, 2500, 9000, .01, r, [(0, .3), (.1, 1), (n, .05)]), .5)), .25, .6, r)


@sound(DANGER, tail=.08)
def slam_myrr(r):
    n = .8
    cracks = [(layer((modes(r.uniform(480, 900), (1, 2.4, 4.1), .14, .03, r, .7), .9), (band(.03, 1000, 6000, r) * fall(.03, .007), 1.1)), .8, .045 * i + r.uniform(0, .015)) for i in range(5)]
    return hall(layer((drive(tone(glide(.5, 260, 60, .05)) * fall(.5, .11), 3), 1), *cracks,
                      (grains(n, 50, 500, 2600, .01, r, [(0, .4), (.15, 1), (n, .05)]), .6)), .2, .6, r)


@sound(DANGER, tail=.08)
def slam_astronomer(r):
    n = .7
    return hall(layer((swept(band(n, 700, 11000, r), curve(n, [(0, 9000), (.2, 3200), (n, 900)]), 1.2) * fall(n, .11, .001), 1.9),
                      (tone(curve(n, [(0, 1500), (.09, 420), (n, 160)]), shape='saw') * fall(n, .08), .6),
                      (drive(tone(glide(.4, 280, 70, .05)) * fall(.4, .1), 3), .9)), .2, .6, r)


@sound(DANGER, tail=.1)
def slam_nine(r):
    n = .75
    stab = sum(tone(note(p), n, 'square') for p in ('D4', 'Ab4', 'D5', 'F5'))
    return hall(layer((swept(stab, curve(n, [(0, 5500), (.25, 2600), (n, 900)]), 1.1) * fall(n, .16, .003), .75),
                      (drive(tone(glide(.4, 330, 80, .035)) * fall(.4, .08), 3), .45), (band(.1, 900, 6000, r) * fall(.1, .022), 1.6)), .35, 1.0, r)


@sound(DANGER, tail=.5)
def bell_toll(r):
    n = 2.6
    return hall(layer((modes(note('D4'), BELL, n, .75, r, .9, .5, .001), .7), (modes(note('D5'), BELL[1:], n, .7, r, .75, .5, .001), .75),
                      (band(.08, 900, 5000, r) * fall(.08, .018), 1.4), (drive(tone(glide(.4, 260, 73, .04)) * fall(.4, .10), 3), .35)), .3, 1.4, r)


@sound(DANGER, tail=.1)
def pit_erupt(r):
    n = 1.0
    return hall(layer((swept(band(n, 200, 9000, r), curve(n, [(0, 1500), (.1, 7000), (.4, 2400), (n, 600)]), .9) * curve(n, [(0, 0), (.03, 1), (.3, .5), (n, 0)]) ** 1.2, 2),
                      (drive(tone(glide(.7, 280, 48, .09)) * fall(.7, .18, .004), 4), 1.1),
                      (grains(n, 80, 600, 4200, .012, r, [(0, .1), (.15, 1), (.5, .5), (n, .05)]), .6)), .2, .6, r)


@sound(DANGER, tail=.4)
def boss_reveal(r):  # the gate's own bell and a horn under it: something walks out
    n = 1.9
    horn = sum(tone(note(p) * d, n, 'saw') for p in ('D4', 'A4', 'Eb5') for d in (.996, 1.004))
    return hall(layer((modes(note('D4'), BELL[1:], n, .6, r, .9, .45, .002), .8), (drive(tone(glide(.8, 230, 60, .06)) * fall(.8, .16), 4), .5),
                      (modes(note('D5'), BELL[1:7], n, .5, r, .75, .45, .002), .5),
                      (swept(horn, curve(n, [(0, 500), (.5, 3200), (n, 900)]), 1.3) * curve(n, [(0, 0), (.45, 1), (1.1, .7), (n, 0)]), .42),
                      (band(.1, 700, 4500, r) * fall(.1, .025), 1.2)), .35, 1.4, r)


@sound(DANGER, tail=.15)
def boss_enrage(r):  # a furnace door thrown open on a growl
    n = 1.1
    growl = tone(curve(n, [(0, 95), (.18, 175), (n, 80)]) * (1 + .13 * tone(31, n)), shape='saw')
    return hall(layer((drive(swept(growl, curve(n, [(0, 700), (.2, 3000), (n, 500)]), 2) * curve(n, [(0, 0), (.08, 1), (.5, .8), (n, 0)]), 2), .8),
                      (swept(band(n, 300, 8000, r), curve(n, [(0, 900), (.12, 5500), (n, 800)]), 1.1) * curve(n, [(0, 0), (.1, 1), (n, 0)]) ** 1.5, 1.4),
                      (modes(note('Eb5'), BELL, n, .25, r, .7), .3)), .25, .8, r)


@sound(DANGER, tail=.4)
def boss_fall(r):
    n = 1.8
    down = tone(curve(n, [(0, 330), (.5, 220), (n, 110)]), shape='saw')
    falls = [(drive(tone(glide(.4, r.uniform(500, 700), 150, .05)) * fall(.4, .09), 4), .5, b) for b in (.0, .34, .60, .95)]
    return hall(layer((swept(down, curve(n, [(0, 2600), (n, 300)]), 1.5) * curve(n, [(0, 0), (.05, 1), (n, 0)]), .5), *falls,
                      (grains(n, 160, 500, 3500, .012, r, [(0, .6), (.6, 1), (n, .02)]), .7), (modes(note('D5'), BELL, 1.6, .5, r, .75), .75, .95)), .3, 1.2, r)


# ---- The interface ---------------------------------------------------------------------------------------------------

@sound(UI)
def ui_tap(r):
    return layer((modes(1650, (1, 2.6), .06, .010, r, .5), .7), (band(.015, 2500, 8000, r) * fall(.015, .004, .0004), .8),
                 (tone(glide(.05, 520, 300, .01)) * fall(.05, .010), .4))


@sound(UI, seconds=.4, tail=.03)
def anvil_hold(r):  # the hold's 0.4 s: the bellows and the hammer going back
    n = .4
    rise = curve(n, [(0, .15), (.34, 1), (n, 0)])
    return layer((swept(band(n, 300, 8000, r), curve(n, [(0, 600), (n, 4200)]), 1.8, 'band') * rise, 1.6),
                 (tone(curve(n, [(0, note('D4')), (n, note('D5'))]), shape='saw') * rise ** 2, .22))


@sound(UI, tail=.1)
def anvil_strike(r):
    return hall(layer((modes(880, BLOCK, .8, .20, r, .82, .5), .8), (band(.04, 2000, 9000, r) * fall(.04, .009, .0004), 1.4),
                      (drive(tone(glide(.15, 300, 110, .02)) * fall(.15, .04), 3), .8)), .15, .5, r)


@sound(UI, tail=.3)
def anvil_success(r):
    chord = [(modes(note(p), BELL[1:], 1.3, .38, r, .5, .6, .001), .42, .07 * i) for i, p in enumerate(('D5', 'F#5', 'A5', 'D6'))]
    return hall(layer(*chord, (band(1.0, 5000, 12000, r) * curve(1.0, [(0, 0), (.25, 1), (1, 0)]) ** 2, .16)), .3, 1.0, r)


@sound(UI)
def anvil_miss(r):
    n = .55
    return hall(layer((modes(392, BLOCK[:5], n, .07, r, .8), .8), (modes(415, BLOCK[:4], n, .06, r, .7), .5),
                      (tone(curve(n, [(0, 330), (n, 175)]), shape='saw') * fall(n, .10, .01), .3), (grains(n, 18, 900, 2600, .01, r, [(0, 1), (n, .1)]), .4)), .12, .4, r)


@sound(UI, tail=.6)
def defeat(r):  # three bells down and the fire going out
    n = 2.8
    bells = [(modes(note(p), BELL[1:], 1.8, .55, r, .85, .5, .001), .6, b) for p, b in (('A4', 0), ('F4', .45), ('D4', .95), ('D5', .95))]
    return hall(layer(*bells, (drive(tone(glide(.7, 220, 60, .07)) * fall(.7, .14), 3), .35, .95),
                      (swept(band(n, 300, 5000, r), curve(n, [(0, 2600), (n, 350)]), 1) * curve(n, [(0, .3), (1, .5), (n, 0)]), .4)), .35, 1.5, r)


@sound(UI, tail=.6)
def victory(r):  # the forge's bells up the same steps, and the anvil under them
    n = 2.6
    bells = [(modes(note(p), BELL[1:], 1.8, .5, r, .6, .6, .001), .45, b) for p, b in
             (('D5', 0), ('F#5', .16), ('A5', .32), ('D6', .54), ('A5', .54), ('F#5', .54), ('D7', .80))]
    brass = sum(tone(note(p) * d, n, 'saw') for p in ('D4', 'A4', 'F#5') for d in (.997, 1.003))
    clang = modes(880, BLOCK, .7, .16, r, .8)
    return hall(layer(*bells, (clang, .4), (clang, .6, .54), (swept(brass, curve(n, [(0, 400), (.7, 2600), (n, 500)]), 1) * curve(n, [(0, 0), (.6, 1), (1.4, .7), (n, 0)]), .22),
                      (band(n, 5000, 12000, r) * curve(n, [(0, 0), (.6, 1), (n, 0)]) ** 2, .10)), .35, 1.4, r)


# ---- The floors: 16 s, made in a circle so the loop has no seam -----------------------------------------------------

LOOP = 16.0


def _around(length, *events):
    """Sounds laid on a ring: what runs past the end comes round to the start."""
    out = np.zeros(length)
    for x, level, at in events:
        i = (int(at * SR) + np.arange(len(x))) % length
        np.add.at(out, i, x * level)
    return out


def _slow(turns, low, high, phase=0.0):
    """A level that breathes a whole number of times a loop."""
    t = time(LOOP)
    return low + (high - low) * (.5 + .5 * np.sin(TAU * turns * t / LOOP + phase))


def _hum(pitch):
    """The nearest pitch that closes its last cycle at the loop's end."""
    return round(pitch * LOOP) / LOOP


def _hums(*parts):
    t = time(LOOP)
    return sum(level * np.sin(TAU * _hum(p) * t) for p, level in parts)


def _far(x, r, seconds=1.6):
    return hall(shelf(x, None, 1800), .9, seconds, r, 1800)


@sound(AMBIENT)
def floor_foundry(r):  # embers breathing, a hammer far off
    hits = [(_far(modes(520, BLOCK, .6, .12, r, .7), r), .10, a) for a in (2.1, 2.9, 9.4, 10.2, 11.0)]
    pops = grains(LOOP, 90, 1200, 4200, .006, r, ring=True)
    return layer((band(LOOP, 70, 420, r) * _slow(3, .6, 1), 1), (band(LOOP, 500, 1600, r) * _slow(5, .1, .35, 1), .5),
                 (_hums((73.4, .10), (110, .05), (146.8, .03)), 1), (_around(int(LOOP * SR), *hits), 1), (pops, .06))


@sound(AMBIENT)
def floor_vaults(r):  # cold air in glass, single drops
    drops = [(_far(tone(curve(.09, [(0, 1500 * k), (.09, 2300 * k)])) * fall(.09, .02), r, 2.2), .14, a) for k, a in
             ((1, 1.2), (.8, 4.7), (1.15, 6.0), (.9, 9.9), (1.05, 13.1))]
    return layer((band(LOOP, 300, 1100, r) * _slow(2, .35, 1), .6), (band(LOOP, 80, 240, r), .6),
                 (_hums((440, .02), (443, .02), (659.3, .014), (662, .014)) * _slow(1, 0, 1), 1), (_around(int(LOOP * SR), *drops), 1))


@sound(AMBIENT)
def floor_gardens(r):  # leaves, a creaking bough, dusk insects very low
    chirr = np.maximum(0, np.sin(TAU * _hum(21) * time(LOOP))) ** 4 * np.sin(TAU * _hum(3100) * time(LOOP)) * np.maximum(0, _slow(4, -1.2, 1))
    creaks = [(_far(modes(230, (1, 2.4, 4.1), .5, .1, r, .6), r), .10, a) for a in (3.3, 7.8, 8.1, 14.0)]
    return layer((band(LOOP, 500, 2600, r) * _slow(3, .15, 1), .55), (band(LOOP, 90, 300, r) * _slow(2, .6, 1, 2), .7), (chirr, .018),
                 (_around(int(LOOP * SR), *creaks), 1))


@sound(AMBIENT)
def floor_choir(r):  # a low open fifth on far pipes, slow gears
    teeth = [(_far(modes(900 if i % 4 else 640, BAR[:3], .1, .02, r, .6), r, 1.0), .05 if i % 4 else .08, i * .5 + .25) for i in range(32)]
    pipes = _hums((73.4, .09), (110, .08), (146.8, .06), (147.3, .06), (220, .035), (220.6, .035), (293.7, .015))
    return layer((pipes * _slow(2, .5, 1), 1), (band(LOOP, 80, 500, r), .5), (_around(int(LOOP * SR), *teeth), 1))


@sound(AMBIENT)
def floor_observatory(r):  # wind over the dome, ash ticking on brass
    return layer((band(LOOP, 250, 900, r) * _slow(3, .2, 1), .8), (band(LOOP, 900, 1800, r) * _slow(5, 0, .6, .7), .35),
                 (_hums((98, .05), (130.8, .04), (155.6, .03), (156.1, .03)) * _slow(1, .4, 1, 2), 1), (grains(LOOP, 140, 2200, 5200, .004, r, ring=True), .05))


# ---- Writing -----------------------------------------------------------------------------------------------------------

META = '''fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: {format}
    quality: {quality}
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 1
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
'''
VORBIS, ADPCM = 1, 2
DECOMPRESSED, COMPRESSED = 0, 1


def settings(seconds, ambient):
    """Short and frequent: ADPCM, unpacked once (a voice costs nothing to start). Longer: Vorbis, unpacked at load. The
    loops: Vorbis, kept packed (16 s unpacked is 0.7 MB each)."""
    if ambient:
        return VORBIS, COMPRESSED, .3
    return (ADPCM, DECOMPRESSED, 1) if seconds <= .5 else (VORBIS, DECOMPRESSED, .5)


def packed_bytes(seconds, rate, format, quality):
    """What the clip weighs in the APK, reckoned: ADPCM is 4.5 bits a sample (Unity's 3.5:1); Vorbis mono at 44.1 kHz about
    32 + 64 x quality kbit/s and in proportion to the rate, plus 4 kB of headers and codebook seek data a clip."""
    if format == ADPCM:
        return seconds * rate * 2 / 3.5 + 200
    return seconds * (32000 + 64000 * quality) * (rate / 44100) / 8 + 4000


def render(name, variant):
    make, target, variants, seconds, tail = SOUNDS[name]
    seed = int.from_bytes(hashlib.sha256(f'cryptforge {name} {variant}'.encode()).digest()[:8], 'little')
    x = make(np.random.default_rng(seed))
    if target != AMBIENT:
        return finish(x, target, tail=tail, seconds=seconds), SR
    # A loop is never trimmed or faded: halved in rate in the frequency domain, where it is still a circle.
    x = x[:int(LOOP * SR)]
    spectrum = np.fft.rfft(x)
    keep = int(LOOP * AMBIENT_RATE / 2)
    f = np.fft.rfftfreq(len(x), 1 / SR)[:keep + 1]
    y = np.fft.irfft(spectrum[:keep + 1] * (f > 30) / (1 + (f / 9500) ** 12), int(LOOP * AMBIENT_RATE)) * .5
    y *= 10 ** ((target - loudness(y, AMBIENT_RATE, 1.0)) / 20)
    return y, AMBIENT_RATE


def write(name, variant, x, rate):
    path = os.path.join(OUT, f'{name}_{variant}.wav')
    noise = np.random.default_rng(7).random((2, len(x)))
    samples = np.round(x * 32767 + (noise[0] - noise[1]) * (np.abs(x) > 0)).clip(-32767, 32767).astype('<i2')
    with wave.open(path, 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(rate)
        f.writeframes(samples.tobytes())
    format, load, quality = settings(len(x) / rate, SOUNDS[name][1] == AMBIENT)
    guid = hashlib.sha256(f'cryptforge sound {name}_{variant}'.encode()).hexdigest()[:32]
    with open(path + '.meta', 'w', newline='\n') as f:
        f.write(META.format(guid=guid, load=load, format=format, quality=quality))
    return packed_bytes(len(x) / rate, rate, format, quality)


def main(names):
    os.makedirs(OUT, exist_ok=True)
    total = clips = 0
    for name in names or SOUNDS:
        for variant in range(1, SOUNDS[name][2] + 1):
            x, rate = render(name, variant)
            size = write(name, variant, x, rate)
            total += size
            clips += 1
            print(f'{name}_{variant}: {len(x) / rate:.2f} s, {size / 1000:.1f} kB')
    print(f'{clips} clips, {total / 1e6:.2f} MB in the APK (reckoned)')


if __name__ == '__main__':
    main(sys.argv[1:])
