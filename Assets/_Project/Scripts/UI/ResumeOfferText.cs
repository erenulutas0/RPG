using Cryptforge.Core;
using Cryptforge.Localisation;

namespace Cryptforge.UI
{
    // The resume offer's words (ResumeOfferView), in the language the game speaks (docs/60). The Turkish is a draft the
    // owner has not approved (docs/83 section 2): it shows only behind development/resume.txt. Resume itself is the pause's
    // own word (PrototypeTextDefinition.ResumeLabel).
    public static class ResumeOfferText
    {
        // The floor stands last: a Turkish suffix after the number would change with it.
        public static string Title(int floorNumber) =>
            Loc.Format("resume.offer", "Your climb was kept: floor {floor}", ("floor", floorNumber));
        public static string Detail(string hero, string tier) =>
            Loc.Format("resume.offer_detail", "{hero} on {tier}", ("hero", hero), ("tier", tier));
        public static string NewRun => Loc.Text("resume.new_run", "New run");
        public static string NewRunNote => Loc.Text("resume.new_run_note", "A new run ends the kept climb.");
        public static string EndTitle => Loc.Text("resume.end_title", "End the kept climb?");
        public static string EndDetail => Loc.Text("resume.end_detail", "The climb's level, weapons and upgrades are lost. This cannot be undone.");
        public static string EndClimb => Loc.Text("resume.end_confirm", "End climb");
        public static string BankedKept => Loc.Text("resume.banked_kept", "Gold and items secured at the gates stay yours.");
        public static string NotKeptTitle => Loc.Text("resume.not_kept_title", "Your climb could not be resumed");
        public static string NewRunStarts => Loc.Text("resume.new_run_starts", "A new run starts.");

        public static string Reason(ResumeReason reason) => reason switch
        {
            ResumeReason.AnotherBuild => Loc.Text("resume.not_kept_another_build", "It was saved by another version of the game."),
            ResumeReason.NewerFormat => Loc.Text("resume.not_kept_newer_format", "It was saved by a newer version of the game."),
            ResumeReason.Damaged => Loc.Text("resume.not_kept_damaged", "Its save was damaged."),
            ResumeReason.Changed => Loc.Text("resume.not_kept_changed", "The game has changed since it was saved."),
            _ => string.Empty
        };
    }
}
