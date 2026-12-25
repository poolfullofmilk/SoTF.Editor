---
paths:
  - "SoTF.Editor.Data/Resources/*.resx"
  - "SoTF.Editor.Data/Resources/*.cs"
  - "SoTF.Editor.Data/Helpers/Formatter.cs"
  - "SoTF.Editor.Services/Settings/AppCulture.cs"
  - "SoTF.Editor.Desktop/Components/Shared/Common/LanguagePicker.razor*"
---

# Texts And Languages

## Languages

- Every `SharedResource*.resx` holds the same keys and placeholders, none empty, or the round trip fails.
- A new language is a resx with every key plus a line in `AppText.Languages`.
- `AppText.Culture` is the one source of the language. Setting `CultureInfo` does nothing: the WPF dispatcher keeps the startup thread culture.
- The picker compares full culture names, so `pt-BR` never reads as `pt`.
- Item, creature and structure names stay English in every language (`GameNames.resx`), as the game shows them.
- Caves and bunkers stay English too and carry the map's names in `GameData.json`. Surface and Raft are words, so they are translated.
- Keys built at runtime (`ActorType9`, `SettingGameDaysInfo`) come only from `TextKeys`. A Debug start asserts on any missing one.
- `AppText.Has` takes no parent culture fallback, so every missing key counts.

## Words

- One word per idea in every language. Savegame: Spielstand, partie, kayıt. Backup: Backup, copie de secours, yedek. Storage: Lager, rangement, depo. Follower: Begleiter, compagnon, yoldaş. Structure: Bauwerk, construction, yapı. Zipline: Seilrutsche, tyrolienne, zipline. Item: Gegenstand, objet, eşya. NPC: NPC, PNJ, NPC. Host: Host, hôte, kurucu.
- Spanish (tú): partida, respaldo, almacén, acompañante, estructura, tirolina, objeto, NPC, anfitrión.
- Brazilian Portuguese (você): save, backup, armazenamento, companheiro, estrutura, tirolesa, item, NPC, anfitrião.
- Polish (ty): zapis, kopia, magazyn, towarzysz, budowla, tyrolka, przedmiot, NPC, host.
- Russian (вы): сохранение, бэкап, хранилище, спутник, постройка, зиплайн, предмет, NPC, хост.
- German says du, French vous, Dutch je. Turkish sentences say siz, buttons use bare verbs.
- A message puts its count after a colon in every language but Turkish: at 1 a plural reads wrong, and Polish and Russian endings follow the number. The title of a joined save has a text for one day instead (`JoinedGameNameOneDay`).
- Turkish puts a name placeholder after a colon, for its case endings.
- French puts a no-break space before a colon, French and German one before a percent sign, so a label built in code goes through `LabelValue` or `Percent`.
- Influence types read Player, Cannibal NPCs and Creepy NPCs, so feelings towards NPCs never read as a kind of follower.

## Casing

- Longer sentences end without a full stop, with two sentences only the last goes without.
- Title Case keeps joining words lower case (the owner): the English list in `ui.md`, plus Dutch de, het, een, en, of, in, op, van, aan, met, tot, om, te, bij, uit. German der, die, das, den, dem, des, ein, eine, einen, einem, einer, und, oder, in, im, an, am, auf, aus, bei, mit, nach, von, vom, zu, zum, zur, für, als, bis, pro. French le, la, les, l', un, une, des, du, de, d', et, ou, à, au, aux, en, dans, sur, par, pour, avec, sans, vers, entre. Turkish ve, veya, ile, ya, da, de, için, gibi, ki.
- The first and last word and a word after a colon keep their capital, and so does Sons Of The Forest. Tabs drop MudBlazor's uppercase.

## Shapes

- A count sits after its name, greyed, never in brackets.
- `Formatter.JoinParts` drops a missing part and its separator.
- A short tooltip is Title Case and puts a value after a colon, an explaining one stays a sentence.
- What needs explaining gets an `InfoIcon` tooltip, never a caption or button. Keys are the label key plus `Info`. Inside a switch label `AppShell.js` cancels its click.
- Labels stay on one line at 1600 x 845 in every language: cut the text until it fits.
- Numbers follow the Windows format, a count that can pass a thousand with `N0`. Shown dates are `dd-MM-yyyy HH:mm` through `Formatter` (the owner). File and folder names stay `yyyy-MM-dd HH-mm-ss`.
- Positions read `X -65,91 · Y 153,35 · Z -376,21`: commas between axes blurred into the decimal comma.
- Item and map searches drop accents (`Formatter.Normalize`). List searches use `Formatter.Matches`, ordinal, so a Turkish Windows still finds Item as item.
- Nunito ships a Cyrillic subset for Russian (`Nunito-Cyrillic.woff2`).
