# Third-party front-end files

These files are served by the shop itself, so every page works without an internet connection.
They were downloaded unchanged from the public CDN (only the source-map comment was removed from the two Bootstrap files).

| Folder | Library | Version | Licence | Downloaded from |
|---|---|---|---|---|
| `bootstrap/` | Bootstrap (CSS + JS bundle with Popper) | 5.3.3 | MIT | cdn.jsdelivr.net/npm/bootstrap@5.3.3 |
| `bootstrap-icons/` | Bootstrap Icons (CSS + font) | 1.11.3 | MIT | cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3 |
| `jquery/` | jQuery | 3.7.1 | MIT | cdn.jsdelivr.net/npm/jquery@3.7.1 |
| `jquery-validation/` | jQuery Validation | 1.21.0 | MIT | cdn.jsdelivr.net/npm/jquery-validation@1.21.0 |
| `jquery-validation-unobtrusive/` | jQuery Unobtrusive Validation | 4.0.0 | MIT | cdn.jsdelivr.net/npm/jquery-validation-unobtrusive@4.0.0 |
| `fonts/` | Inter (one variable font with every weight, latin + latin-ext) | Google Fonts v21 | SIL Open Font License 1.1 | fonts.gstatic.com |
| `fonts/` | Bricolage Grotesque (headlines), variable, latin + latin-ext | Google Fonts | SIL Open Font License 1.1 (`BricolageGrotesque-OFL.txt`) | fonts.gstatic.com |
| `fonts/` | Hanken Grotesk (text), variable, latin + latin-ext | Google Fonts | SIL Open Font License 1.1 (`HankenGrotesk-OFL.txt`) | fonts.gstatic.com |

jQuery and the two validation scripts are loaded only on pages with forms (`Views/Shared/_ValidationScriptsPartial.cshtml`).
