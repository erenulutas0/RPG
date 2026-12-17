using System;
using Cryptforge.Localisation;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 55, Localisation/: the rules a mutant survived in the files Tools/CombatChecks compiles, each stated as a
    // test.
    public sealed class MutantsLocalisationTests
    {
        private Language? _override;
        private Language _chosen;
        private LocTable _table;
        private Action<string> _warn;

        [SetUp]
        public void Remember()
        {
            _override = Loc.Override;
            _chosen = Loc.Chosen;
            _table = Loc.Table;
            _warn = Loc.Warn;
        }

        [TearDown]
        public void Restore()
        {
            Loc.UseTable(_table);
            Loc.SetLanguage(_chosen);
            Loc.Override = _override;
            Loc.Warn = _warn;
        }

        // ContentKeys.cs:35: a capital inside a word is that word's letter, lower-cased - only a gap (a space, a dash) makes
        // the underscore, never the capital itself.
        [Test]
        public void ACapitalInsideAWordJoinsItInARoomsKey()
        {
            Assert.That(ContentKeys.Room("McKay's Vault"), Is.EqualTo("room.mckays_vault.name"));
            Assert.That(ContentKeys.Room("The OldForge"), Is.EqualTo("room.the_oldforge.name"));
        }

        // Loc.cs:189: lower case keeps a rich-text tag as it is and reads on after its '>' - the tag is written once.
        [Test]
        public void TurkishLowerCaseKeepsTagsWhole()
        {
            Assert.That(Loc.LowerFor(Language.Turkish, "<b>IŞIK</b> <size=34>İZ</size>"), Is.EqualTo("<b>ışık</b> <size=34>iz</size>"));
            Assert.That(Loc.LowerFor(Language.English, "<b>LIGHT</b>"), Is.EqualTo("<b>light</b>"));
        }

        // Loc.cs:205: with no Warn (the pure tests, the simulation) a fallback says nothing and throws nothing - the English
        // stands in, then the key.
        [Test]
        public void AFallbackWithNoWarnSaysNothing()
        {
            Loc.Warn = null;
            Loc.UseTable(LocTable.Parse(LocTable.Header + "\nrow.english_only\tOnly English\t"));
            Loc.Override = Language.Turkish;
            Assert.That(Loc.Text("row.missing", "Fallback"), Is.EqualTo("Fallback"));
            Assert.That(Loc.Text("row.english_only"), Is.EqualTo("Only English"));
            Assert.That(Loc.Text("row.missing"), Is.EqualTo("row.missing"));
            Assert.That(Loc.Format("row.missing", "{0} gold", 5), Is.EqualTo("5 gold"));
        }

        // LocFormat.cs:29: a placeholder's text keeps a format of one letter ("{chance:P}", "{0:N}") - the table's checks compare
        // the English's placeholders with the Turkish's by this text.
        [Test]
        public void APlaceholderKeepsAOneLetterFormat()
        {
            Assert.That(LocFormat.Placeholders("{chance:P} and {0:N} and {1}").ConvertAll(p => p.ToString()),
                Is.EqualTo(new[] { "{chance:P}", "{0:N}", "{1}" }));
        }

        // LocFormat.cs:38: a template that opens a brace it never closes is malformed even when the brace is its first
        // character - Loc then falls back to the English.
        [Test]
        public void ATemplateThatStartsWithAnOpenBraceIsMalformed()
        {
            Assert.That(LocFormat.TryApply("{oops", null, new object[0], null, out _), Is.False);
            Assert.That(LocFormat.TryApply("}oops", null, new object[0], null, out _), Is.False);
            Assert.That(LocFormat.TryApply("plain", null, null, null, out string plain), Is.True);
            Assert.That(plain, Is.EqualTo("plain"));
        }

        // LocFormat.cs:147: an indexed placeholder ("{0}") given only named values cannot be filled - false, never thrown,
        // and Loc falls back to the English.
        [Test]
        public void AnIndexedPlaceholderWithOnlyNamedValuesIsNotFilled()
        {
            Assert.That(LocFormat.TryApply("{0} gold", null, null, new[] { ("gold", (object)5) }, out _), Is.False);
            Assert.That(LocFormat.TryApply("{gold} gold", null, new object[] { 5 }, null, out _), Is.False, "and a named one given only indexed");
        }

        // LocTable.cs:155: a spreadsheet's empty quoted cell ("") is an empty text, as the two quotes of any quoted cell are
        // taken off - not two quote marks.
        [Test]
        public void AnEmptyQuotedCellIsEmpty()
        {
            LocTable table = LocTable.Parse(LocTable.Header + "\nrow.quoted\t\"Text\"\t\"\"");
            Assert.That(table.TryGet("row.quoted", out LocEntry entry), Is.True);
            Assert.That((entry.English, entry.Turkish), Is.EqualTo(("Text", string.Empty)));
        }

        // RichText.cs:22: a tag's name is read whole, its 'a's included - <material=2> is the tag RichText names, kept whole
        // by Loc.Upper.
        [Test]
        public void TheMaterialTagIsATag()
        {
            Assert.That(RichText.TagLength("<material=2>x", 0), Is.EqualTo(12));
            Assert.That(RichText.TagLength("</color>", 0), Is.EqualTo(8));
            Assert.That(Loc.UpperFor(Language.English, "<material=2>ash</material>"), Is.EqualTo("<material=2>ASH</material>"));
        }

        // RichText.cs:30: a tag's value the text ends inside ("<size=34" and nothing after) is no tag - read to the text's end
        // and never past it.
        [Test]
        public void ATagCutAtTheTextsEndIsNoTag()
        {
            Assert.That(RichText.TagLength("<size=34", 0), Is.Zero);
            Assert.That(Loc.UpperFor(Language.English, "ash <size=34"), Is.EqualTo("ASH <SIZE=34"));
        }

        // RichText.cs:60 and :83: the checks name what is wrong - a closing tag with nothing open, one that closes another
        // tag, a tag never closed - by the tag's whole name, its 'z' included.
        [Test]
        public void TheTagChecksNameTheFault()
        {
            string Problem(string text)
            {
                Assert.That(RichText.TryTags(text, out _, out string problem), Is.False, text);
                return problem;
            }
            Assert.That(Problem("x</b>"), Is.EqualTo("</b> closes nothing"));
            Assert.That(Problem("<i>x</b>"), Is.EqualTo("</b> closes <i>"));
            Assert.That(Problem("<size=34>x"), Is.EqualTo("<size> is never closed"));
        }

        // RichText.cs:103: only the names RichText lists are tags - "<word>" is plain text, upper-cased with the rest.
        [Test]
        public void AnUnlistedNameIsNoTag()
        {
            Assert.That(RichText.TagLength("<word>", 0), Is.Zero);
            Assert.That(Loc.UpperFor(Language.English, "a <word> b"), Is.EqualTo("A <WORD> B"));
        }
    }
}
