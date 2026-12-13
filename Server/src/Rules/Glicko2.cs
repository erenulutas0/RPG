namespace Cryptforge.Server.Rules;

// The hidden ranked rating (docs/73 task 09, docs/55 section 3.5): Glicko-2 as Mark Glickman's paper "Example of the
// Glicko-2 system" (2012) gives it - a rating, its deviation and its volatility, on the Glicko scale (1500, 350, 0.06
// for a new player). The rating is never sent to a phone.
//
// The arena is asynchronous, so a rating period is one fight: both sides are updated by that one game against the
// other's rating before it. Between fights a player's deviation grows as the paper's step 6 does for a period without
// games, once per idle day, so a returning player's rating moves faster again.
public readonly record struct Glicko(double Rating, double Deviation, double Volatility)
{
    public static readonly Glicko New = new(1500, 350, 0.06);

    // The system constant tau: how much volatility may change; the paper suggests 0.3 to 1.2.
    public const double Tau = 0.5;
    private const double Scale = 173.7178;
    private const double Epsilon = 0.000001;
    // A deviation never grows past a new player's.
    public const double MaxDeviation = 350;

    // The outcome of games against these opponents (score 1 a win, 0.5 a draw, 0 a loss), all in one rating period.
    public Glicko After(IReadOnlyList<(Glicko opponent, double score)> games)
    {
        ArgumentNullException.ThrowIfNull(games);
        double mu = (Rating - 1500) / Scale;
        double phi = Deviation / Scale;
        if (games.Count == 0)
            return this with { Deviation = Math.Min(MaxDeviation, Math.Sqrt(phi * phi + Volatility * Volatility) * Scale) };

        // Steps 3-4: the estimated variance and the improvement.
        double vInverse = 0, deltaSum = 0;
        foreach ((Glicko opponent, double score) in games)
        {
            if (score is not (0 or 0.5 or 1))
                throw new ArgumentOutOfRangeException(nameof(games), "A score is 0, 0.5 or 1.");
            double muJ = (opponent.Rating - 1500) / Scale;
            double phiJ = opponent.Deviation / Scale;
            double g = G(phiJ);
            double e = E(mu, muJ, phiJ);
            vInverse += g * g * e * (1 - e);
            deltaSum += g * (score - e);
        }
        double v = 1 / vInverse;
        double delta = v * deltaSum;

        // Step 5: the new volatility, by the Illinois algorithm.
        double a = Math.Log(Volatility * Volatility);
        double F(double x)
        {
            double ex = Math.Exp(x);
            return ex * (delta * delta - phi * phi - v - ex) / (2 * Math.Pow(phi * phi + v + ex, 2)) - (x - a) / (Tau * Tau);
        }
        double A = a, B;
        if (delta * delta > phi * phi + v)
        {
            B = Math.Log(delta * delta - phi * phi - v);
        }
        else
        {
            int k = 1;
            while (F(a - k * Tau) < 0)
                k++;
            B = a - k * Tau;
        }
        double fA = F(A), fB = F(B);
        for (int i = 0; Math.Abs(B - A) > Epsilon && i < 100; i++)
        {
            double C = A + (A - B) * fA / (fB - fA);
            double fC = F(C);
            if (fC * fB <= 0)
            {
                A = B;
                fA = fB;
            }
            else
            {
                fA /= 2;
            }
            B = C;
            fB = fC;
        }
        double sigma = Math.Exp(A / 2);

        // Steps 6-8: the new deviation and rating.
        double phiStar = Math.Sqrt(phi * phi + sigma * sigma);
        double phiNew = 1 / Math.Sqrt(1 / (phiStar * phiStar) + 1 / v);
        double muNew = mu + phiNew * phiNew * deltaSum;
        return new Glicko(muNew * Scale + 1500, Math.Min(MaxDeviation, phiNew * Scale), sigma);
    }

    public Glicko After(Glicko opponent, double score) => After(new[] { (opponent, score) });

    // `days` rating periods without a game: the deviation grows as step 6 says, never past a new player's.
    public Glicko Idle(int days)
    {
        if (days <= 0)
            return this;
        double phi = Deviation / Scale;
        double grown = Math.Sqrt(phi * phi + days * Volatility * Volatility) * Scale;
        return this with { Deviation = Math.Min(MaxDeviation, grown) };
    }

    // The expected score against another player, from 0 to 1.
    public double Expected(Glicko opponent) =>
        E((Rating - 1500) / Scale, (opponent.Rating - 1500) / Scale, opponent.Deviation / Scale);

    private static double G(double phi) => 1 / Math.Sqrt(1 + 3 * phi * phi / (Math.PI * Math.PI));

    private static double E(double mu, double muJ, double phiJ) => 1 / (1 + Math.Exp(-G(phiJ) * (mu - muJ)));
}
