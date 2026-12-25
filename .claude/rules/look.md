---
paths:
  - "SoTF.Editor.Desktop/**/*.razor"
  - "SoTF.Editor.Desktop/**/*.razor.cs"
  - "SoTF.Editor.Desktop/Components/Shared/**/*.cs"
  - "SoTF.Editor.Desktop/wwwroot/CSS/**"
  - "SoTF.Editor.Desktop/wwwroot/JS/AppShell.js"
  - "SoTF.Editor.Desktop/Theming/**"
  - "SoTF.Editor.Desktop/Interop/**"
  - "SoTF.Editor.Desktop/MainWindow.xaml*"
  - "SoTF.Editor.Desktop/App.xaml*"
  - "SoTF.Editor.Desktop/app.manifest"
---

# Layout And Controls

Where this file differs from `ui.md`, this app keeps its own way. It does not use `LetsShared`.

## Layout

- List pages fill the window and end `--page-bottom` above it (`page-fill`, `fill`, `fill-column`, `fit`). Never size a panel with `%` or `vh`: it misses the bottom margin.
- Lists and tables shrink to their rows. A list page shows its pick only while the list shows it.
- Lists run edge to edge: the paper is `panel-flush`, each row has its own `px-4`. Never a padded paper around an inset list.
- Cards sit straight on the page, never inside a panel (the owner). A scrolling group wraps in `card-scroll`, so shadows are not cut.
- List pages keep a `side-panel` of fixed width beside a `main-panel`, never a grid split: only the main panel follows the window (the owner). Below 1440 px it narrows.
- The menu is as wide as its longest name in that language needs, with 28 px behind the name for the change dot and the undo button.
- Inputs never stretch with the window: use `fixed-width`. A `Header` keeps its actions on one line and only its title truncates.
- A virtualized table keeps its columns with `fixed-columns` and a `ColGroup`. Virtualized rows share one height, or scrolling jumps.
- A dialog's content ends 24 px above its actions, or the scroll clips a raised section's shadow.
- Fixed column tables set `--table-min-width` and scroll sideways.
- `panel-flush` hides overflow and beats `overflow-y-auto`: `.panel-flush.overflow-y-auto` brings scrolling back.

## Controls

- Buttons are never outlined: filled for actions, text for quiet ones. Filled blue, picked chips, info alerts, info icons and a dialog's red removal are tonal, only accents stay solid (the owner).
- A choice between two views is a `MudButtonGroup` of small filled buttons.
- Up to three `setting-choices` share the width equally, four take the width of their words: equal ones cut Russian at 1280 px.
- No ripple. No keyboard shortcuts (the owner): WebView2's browser keys are off, Escape only closes the menu, then the dialog.
- What selects or opens carries `role="button"`, `tabindex` and `data-keyclick`, and `AppShell.js` answers Enter and Space.
- A disabled control gets no tooltip: `Tooltip` takes `Disabled` with the same condition. A few stay clickable to say why.
- Every number field is `NumberField`. Only stat values hide their spin buttons (the owner).
- Every list search is `SearchField`. It matches every text column a row shows, never an input.
- Repeated rows hold no popover component (`Tooltip`, `MudSelect`, `MudMenu`): use `title` and one shared menu at the cursor. Per row ones made storage switches twice as slow and leaked into the popover provider.
- The shared menu is opened by `data-menu-at` buttons. Storage's menu sits in the header, since MudBlazor never places a menu whose anchor scrolled away.
- Row and card actions always show, never only on hover (the owner). A row's delete is grey until aimed at.
- Fields are `Variant.Outlined`. On a page a field has no MudBlazor `Label` (it squeezes in the dense box), dialogs keep theirs.
- A dialog closes with its X only, never Cancel or OK, and its action says what it does (Apply to 38). `ConfirmDialog` keeps Yes and No and hides the X, and its Yes is red for a removal.
- The provider makes a dialog Small and full width, so `DialogOptions` name only what differs. Its title comes from `ShowAsync`, never a `TitleContent`. A question drops the full width, or it stretches.
- A dialog whose own field takes the focus sets `DefaultFocus.None` on its `MudDialog`, or the focus trap takes it back. The one in `DialogOptions` is ignored.
- Tooltips are centred without line breaks and hide while a menu is open.
- Tiles hold pictures: a PNG gets a dark inset tile (`.thumb[src$=".png"]`).
- Bars use the game's colours (`StatColors`), one per hue in the whole app. `StatSlider` colours its bar by overriding `--mud-palette-info` on it alone.
- Greys are three steps of white from the theme, MudBlazor's own sat off them. Hover darkens.
- A group title is underlined in blue, so people see where a group starts (the owner).
- Lists sort by what they show unless order means something: armour by strength, backups and saves newest first, settings in the game's order, storages in save order, families by size, Surface and the player first.
- Snackbars stop at 92% opacity (the owner).
- Sliders carry no `ValueLabel`.
- A pulse ends after three rounds: the editor stands open beside the game. A picked mark on the map carries a `@key`, or only the first pick pulses.
- `MudSelect` and `RoundedSelect` put `Class` on an inner element: place them with a `MudElement` around.
- Event modifiers such as `@onclick:stopPropagation` work only on HTML elements.
- A child's event re-renders only the child: `PoiDetails` calls `OnMapChanged`.

## Chromium And MudBlazor Traps

- `MudThemeProvider` carries `DefaultScrollbar`: its injected `scrollbar-width: thin` beats the `::-webkit-scrollbar` rules and brings arrows back.
- Icons are Material Rounded: `RoundedSelect`, `RoundedCheckBox`, `RoundedChipSet` and `NumberField` replace Filled defaults.
- `.mud-tabs-panels` has a 0.3 s transition that made tabs grow in slowly: turned off.
- `.mud-table-container` inherits the table's background: at 125% a transparent scroller repaints every frame and scrolls at 30 fps.
- A slider thumb is a 2 px circle scaled six times, lopsided at 125%: CSS gives it a real size.
- The `d-flex` on the badge around Help stops `MudBadge` lifting it 2 px.
- Item pictures are the 128 px files: the 32 px `_tn` ones blur at 125%. Actors without a picture show the question mark.

## The Window

- It opens no larger than the work area, its minimums too, or the title bar lies above the top edge at 125%.
- The start asks for the WebView2 version first, or a PC without the runtime shows an empty dark window.
- A dead or hung page process reloads by itself with the edits still in the view models. A dead browser process does not come back that way and is only logged.
- A second start hands over the foreground before it signals, or the first window only flashes in the taskbar.
- `MainWindow` and WebView2 share `#202020`, so no white flash.
- `PerMonitorV2` in `app.manifest`, or Windows stretches the window as a bitmap. The map resnaps when `devicePixelRatio` changes.
- Zoom and pinch zoom are off: a touchpad pinch resized the whole app.
- `WebResourceRequested` answers only `https://files.local/` for readable `.png` and `.jpg` (a thumbnail being written is a 404). BlazorWebView sends its own requests through it, and answering those breaks the page.
- `WindowIcon` hands the taskbar an icon in exactly the size it shows, or Windows shrinks a bigger one.
