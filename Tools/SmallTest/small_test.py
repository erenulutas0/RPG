"""docs/146: what a handful of testers can tell. Exact sums, no package.

    python Tools/SmallTest/small_test.py            the page's tables
    python Tools/SmallTest/small_test.py 18 5       5 of 18 said so: the true share, and how often that line fires
    python Tools/SmallTest/small_test.py --check    the numbers the page prints
"""
import pathlib
import re
import sys
from math import comb, sqrt


def pmf(n, k, p):
    return comb(n, k) * p ** k * (1 - p) ** (n - k)


def at_least(n, k, p):
    """The chance that k or more of n say so when a share p of all people would."""
    return sum(pmf(n, i, p) for i in range(k, n + 1))


def share(n, k, confidence=0.90):
    """Clopper-Pearson: the true shares that k of n does not rule out."""
    a = (1 - confidence) / 2

    def edge(too_low):
        low, high = 0.0, 1.0
        for _ in range(60):
            middle = (low + high) / 2
            low, high = (middle, high) if too_low(middle) else (low, middle)
        return low

    return (0.0 if k == 0 else edge(lambda p: at_least(n, k, p) < a),
            1.0 if k == n else edge(lambda p: 1 - at_least(n, k + 1, p) > a))


def sign_line(n, chance=0.10):
    """Of n who changed their answer, how many must have gone one way."""
    return next(k for k in range(n // 2 + 1, n + 1) if 2 * at_least(n, k, 0.5) <= chance)


def fisher(a, b, n):
    """Two groups of n, a and b say so: how often chance alone parts them at least so far."""
    both, ways = a + b, comb(2 * n, a + b)
    seen = comb(n, a) * comb(n, b) / ways
    each = (comb(n, i) * comb(n, both - i) / ways for i in range(max(0, both - n), min(n, both) + 1))
    return sum(p for p in each if p <= seen * (1 + 1e-9))


def split_line(a, n, chance=0.10):
    return next((b for b in range(a, n + 1) if fisher(a, b, n) <= chance), None)


def worth(people, runs, likeness):
    """How many independent runs `runs` runs of each of `people` people are worth."""
    return people * runs / (1 + (runs - 1) * likeness)


def group_size(p, q):
    """People a group to tell share p from share q four times in five (two-sided 10 %)."""
    m = (p + q) / 2
    return ((1.6449 * sqrt(2 * m * (1 - m)) + 0.8416 * sqrt(p * (1 - p) + q * (1 - q))) / (q - p)) ** 2


def line(answers, healthy):
    """The smallest count that fires in at most one test of twenty where a share `healthy` of all people would say so anyway."""
    return next(k for k in range(1, answers + 1) if at_least(answers, k, healthy) <= .05)


def split_power(p, q, n=10):
    """How often two groups of n show it when shares p and q of all people would say so."""
    return sum(pmf(n, a, p) * pmf(n, b, q) for a in range(n + 1) for b in range(a + 1, n + 1) if fisher(a, b, n) <= .10)


def percent(x):
    return f"{100 * x:.0f}"


def tables(n=20):
    print(f"k of {n}: the true share, 90 %")
    for k in range(n + 1):
        low, high = share(n, k)
        print(f"  {k:2}  {percent(low)}-{percent(high)} %")
    print("a line: how often it fires (%), by the true share")
    shares = (5, 10, 15, 20, 30, 40, 50)
    for m, k in ((12, 3), (12, 4), (n, 3), (n, 5), (n, 7)):
        print(f"  {k} of {m}: " + "  ".join(f"{s} %: {percent(at_least(m, k, s / 100))}" for s in shares))
    print(f"before and after: {sign_line(n)} of {n} one way; {sign_line(12)} of 12; {sign_line(10)} of 10")
    print("ten against ten: " + ", ".join(f"{a} against {split_line(a, 10)}" for a in range(5)))
    print(f"a true 10 % against 60 % shows in ten against ten {percent(split_power(.1, .6))} times in 100; 30 % against 80 % {percent(split_power(.3, .8))}")
    print("the line by the number of answers (a trouble at 10 %, a taste at 15 %), and how often it finds a true 40 %")
    for a in (9, 10, 12, 14, 16, 18, 20):
        print(f"  {a:2}: " + ", ".join(f"{line(a, h)} ({percent(at_least(a, line(a, h), .4))} %)" for h in (.10, .15)))
    print(f"a win share of one half from those runs: +- {164.5 * sqrt(.25 / worth(20, 15, .1)):.1f} to {164.5 * sqrt(.25 / worth(20, 15, .3)):.1f} points")
    print(f"a healthy game sets off one of the seven lines: {percent(1 - (1 - at_least(20, 5, .1)) ** 4 * (1 - at_least(20, 7, .15)) ** 3)} %")
    print(f"300 runs of 20 people: worth {worth(20, 15, .3):.0f} at a likeness of 0.3, {worth(20, 15, .1):.0f} at 0.1")
    print(f"25 % from 35 %: {group_size(.25, .35):.0f} people a group")


def page_rows(text, head):
    """The cells of the page's table row that begins with `head`, without the first."""
    row = next(l for l in text.splitlines() if l.startswith("| " + head))
    return [c.strip().strip("*") for c in row.strip().strip("|").split("|")][1:]


def check():
    # The page's own tables, read from the page.
    text = (pathlib.Path(__file__).resolve().parents[2] / "docs" / "146_WHAT_TWENTY_TESTERS_CAN_TELL.md").read_text(encoding="utf-8")
    counts = [int(c) for c in page_rows(text, "k | 0")]
    assert page_rows(text, "true share, %") == ["-".join(percent(x) for x in share(20, k)) for k in counts]
    for m, k, head in ((12, 3, "3 of 12"), (12, 4, "4 of 12"), (20, 3, "3 of 20"), (20, 5, "**5 of 20"), (20, 7, "7 of 20")):
        assert page_rows(text, head) == [percent(at_least(m, k, s / 100)) for s in (5, 10, 15, 20, 30, 40, 50)], head
    answers = [int(c) for c in page_rows(text, "Answers received")]
    for head, healthy, finds in (("Line for a **trouble**", .10, "... finds it where four in ten have it"), ("Line for a **matter of taste**", .15, "... finds it where four in ten say it")):
        lines = [line(a, healthy) for a in answers]
        assert page_rows(text, head) == [str(k) for k in lines], head
        assert page_rows(text, finds) == [percent(at_least(a, k, .4)) for a, k in zip(answers, lines)], finds
    for of, one_way in ((20, 15), (15, 12), (12, 10), (10, 9)):
        assert sign_line(of) == one_way and f"{one_way} of {of}" in text
    assert round(100 * (1 - (1 - at_least(20, 5, .1)) ** 4 * (1 - at_least(20, 7, .15)) ** 3)) == int(re.search(r"0\.978\^3 = (\d+) %", text).group(1))
    assert [round(164.5 * sqrt(p * (1 - p) / worth(20, 15, r))) for p, r in ((.5, .1), (.5, .3), (.1, .1), (.1, .3))] == [7, 11, 4, 6]
    assert [tuple(round(100 * x) for x in share(20, k)) for k in (0, 5, 10, 20)] == [(0, 14), (10, 46), (30, 70), (86, 100)]
    assert [round(100 * at_least(20, 5, p)) for p in (.1, .4)] == [4, 95]
    assert [round(100 * at_least(12, 3, p)) for p in (.1, .4)] == [11, 92]
    assert (sign_line(20), sign_line(12), sign_line(10)) == (15, 10, 9)
    assert [split_line(a, 10) for a in (1, 3)] == [6, 8]
    assert (round(worth(20, 15, .3)), round(worth(20, 30, .3))) == (58, 62)
    assert round(group_size(.25, .35), -1) == 260
    print("docs/146's numbers hold")


if __name__ == "__main__":
    words = sys.argv[1:]
    if words == ["--check"]:
        check()
    elif len(words) == 2:
        answers, yes = (int(w) for w in words)
        if not 0 <= yes <= answers or answers == 0:
            sys.exit("usage: small_test.py [answers yes | --check]")
        low, high = share(answers, yes)
        print(f"{yes} of {answers}: the true share is {percent(low)}-{percent(high)} % (90 %)")
        if yes:
            print(f"a line at {yes}: fires in {percent(at_least(answers, yes, .1))} % of tests at a true 10 %, {percent(at_least(answers, yes, .4))} % at 40 %")
    elif words:
        sys.exit("usage: small_test.py [answers yes | --check]")
    else:
        tables()
