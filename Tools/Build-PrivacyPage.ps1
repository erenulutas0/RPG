#requires -Version 7
<#
Makes the public privacy page of docs/59 section 8 step 7 out of its text (docs/store/closed-test-privacy-policy.md): one HTML file, Turkish and
English, that asks nothing of another server and can be put on any web host.

  pwsh -File Tools/Build-PrivacyPage.ps1 -Developer "The name the store shows" -Contact name@example.com

The name and the address become public with the page: only the owner gives them, and neither belongs in this repository. The page is written
under Builds/, which git leaves out. After it is online its https address goes into PrivacyPolicy.PublishedUrl and into Play Console.
#>
param(
  [Parameter(Mandatory)] [string] $Developer,
  [Parameter(Mandatory)] [string] $Contact,
  [datetime] $Date = (Get-Date),
  [string] $Text = "$PSScriptRoot/../docs/store/closed-test-privacy-policy.md",
  [string] $Out = "$PSScriptRoot/../Builds/Release/privacy/index.html"
)
$ErrorActionPreference = 'Stop'
if (-not $Developer.Trim()) { throw 'The developer name is empty.' }
if ($Contact -notmatch '^[^@\s<>"]+@[^@\s<>"]+\.[^@\s<>"]+$') { throw "'$Contact' is not an e-mail address." }

$policy = (Get-Content -Raw -Encoding utf8 $Text) -replace '(?s)<!--.*?-->', '' -replace "`r`n", "`n"
$languages = $policy -split '(?m)^---\s*$' | ForEach-Object Trim | Where-Object { $_ }
if ($languages.Count -ne 2) { throw "Expected the Turkish and the English text with one --- between them, found $($languages.Count) parts." }

function ConvertTo-Section([string] $markdown, [string] $language, [string] $culture) {
  $values = @{
    DEVELOPER_NAME = [Net.WebUtility]::HtmlEncode($Developer.Trim())
    CONTACT_EMAIL = "<a href=`"mailto:$([Net.WebUtility]::HtmlEncode($Contact))`">$([Net.WebUtility]::HtmlEncode($Contact))</a>"
    EFFECTIVE_DATE = $Date.ToString('d MMMM yyyy', [Globalization.CultureInfo]::GetCultureInfo($culture))
  }
  foreach ($name in $values.Keys) { $markdown = $markdown.Replace("{{$name}}", $values[$name]) }
  if ($markdown -match '\{\{[^}]*\}\}') { throw "The text has a placeholder this tool does not know: $($Matches[0])" }
  "<section id=`"$language`" lang=`"$language`">`n$((ConvertFrom-Markdown -InputObject $markdown).Html.Trim())`n</section>"
}
$turkish = ConvertTo-Section $languages[0] 'tr' 'tr-TR'
$english = ConvertTo-Section $languages[1] 'en' 'en-GB'
if ($turkish -notmatch 'Gizlilik' -or $english -notmatch 'Privacy') { throw 'The two languages are not where they were expected.' }
$title = ($languages | ForEach-Object { [Net.WebUtility]::HtmlEncode(($_ -split "`n")[0].TrimStart('#', ' ')) }) -join ' / '

$page = @"
<!DOCTYPE html>
<html lang="tr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>$title</title>
<style>
:root { color-scheme: light dark; }
body { max-width: 42rem; margin: 0 auto; padding: 1.25rem 1.25rem 4rem; font: 1rem/1.6 system-ui, sans-serif; overflow-wrap: anywhere; }
h1 { font-size: 1.6rem; line-height: 1.25; }
section + section { margin-top: 3rem; padding-top: 1.5rem; border-top: 1px solid #8886; }
</style>
</head>
<body>
<nav><a href="#tr" lang="tr">Türkçe</a> &middot; <a href="#en" lang="en">English</a></nav>
<main>
$turkish
$english
</main>
</body>
</html>
"@
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
[IO.File]::WriteAllText([IO.Path]::GetFullPath($Out, $PWD.Path), $page.Replace("`r`n", "`n"), [Text.UTF8Encoding]::new($false))
Write-Host "Written: $([IO.Path]::GetFullPath($Out, $PWD.Path)) ($($page.Length) characters). Read it once in a browser, then put it online."
