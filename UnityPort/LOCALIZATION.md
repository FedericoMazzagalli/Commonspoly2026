# Commonspoly localization and language coverage

## Product requirement

Commonspoly is designed for international use. Do not hard-code the product to a fixed list of four languages. The localization layer accepts BCP-47-style locale identifiers, including regional variants and script variants (examples: `es-AR`, `es-MX`, `pt-BR`, `pt-PT`, `zh-Hans`, `zh-Hant`, `sr-Latn`, `sr-Cyrl`).

The target is to make the game translatable into any language for which a reviewed translation pack and suitable font/layout support can be supplied. This does **not** mean every language is already translated.

## HUD and action catalog coverage

The Spanish built-in catalog now centralizes the HUD/community labels, good-state labels, decision-center headings, action names and descriptions, phase labels, and atmospheric summaries previously supplied only as view-level fallback strings. The English catalog already contains corresponding entries for this group.

A regression test checks representative Spanish and English HUD/action keys. A static catalog audit currently reports 279 Spanish entries and 286 English entries, with 0 duplicate Spanish keys and 0 duplicate English keys. Placeholder audit across shared keys reports 0 mismatches. These are source-level checks only; Unity Editor compilation and test execution remain required.

## Locale preference persistence regression

- Confirming the currently active locale now persists it to PlayerPrefs even when the locale value does not change and no locale-change event is emitted.
- Locale changes also flush the preference immediately, so a selection made shortly before leaving the application is less likely to be lost.
- An Editor regression test covers the already-active-locale case. The test is committed source coverage and has not yet been run in Unity.

## Runtime localization API

`CommonspolyLocalization` is the shared presentation-layer registry:

- `Get(key, fallback)` resolves the active locale, then its parent language (for example `pt-BR` -> `pt`), then Spanish, then the supplied fallback/key.
- `SetLocale(locale)` changes the language and persists the selection in PlayerPrefs.
- `RegisterCatalog(locale, entries)` lets the base game, community packs or future DLC register additional translations without changing the resolver.
- `CurrentLocale`, `CultureInfoForCurrentLocale()` and `IsRightToLeft` expose locale metadata.
- The initial locale is read from the saved preference or detected from the operating system.

Built-in starter strings are supplied for Spanish and English. Other languages are valid locale choices and can be added as independent catalogs; missing strings intentionally fall back rather than displaying blank labels.

## Language coverage plan

The translation pipeline should be open to, at minimum:

- Spanish variants (Argentina, Spain, Mexico and other regional variants)
- English variants
- Portuguese (Brazil and Portugal)
- French, German, Italian, Dutch and other European languages
- Russian, Ukrainian and other Slavic languages
- Arabic, Hebrew, Persian and Urdu (right-to-left)
- Simplified and Traditional Chinese, Japanese and Korean
- Hindi, Bengali, Thai, Vietnamese, Indonesian, Malay and Filipino
- Catalan, Basque, Galician, Afrikaans, Swahili and additional community languages
- Indigenous and minority languages, including languages selected by the communities who speak them

This is an extensible target list, not a claim that translations or fonts are already complete. Indigenous-language translations must be supplied or validated by fluent speakers and the relevant communities; do not invent translations.

## Requirements before declaring a locale supported

1. Complete coverage of menus, HUD, tutorials, accessibility settings, rules text, card names/descriptions, errors, online lobby and platform prompts.
2. Native review of terminology, especially cooperative economics, commons, collective decisions and culturally specific references.
3. Correct pluralization, number/date formatting and text expansion handling.
4. Font assets with the required glyph coverage, fallback fonts, diacritics and combining marks.
5. Layout validation for long strings, CJK line breaking and right-to-left scripts. RTL support requires mirrored layout and bidirectional text handling; a locale flag alone is not sufficient.
6. Keyboard, controller and touch navigation labels localized consistently.
7. A locale QA pass on desktop, handheld, mobile and WebGL builds.

## Current implementation boundary

The localization resolver and extensible catalog registration are in place. The main menu, online lobby, major HUD panels, tutorial, history, card display, board text and environmental event messaging have partial or substantial Spanish/English coverage, but some rule explanations, source-provided labels and platform prompts still require migration and review. No additional language should be advertised as fully translated until its catalog and QA checklist are complete.

## Board content localization status

- Stable board tile codes are the translation identifiers; tile IDs, codes, rules and effects are not translated or modified.
- English board display names are supplied for the full board catalog through `CommonspolyBoardText`. The resolver checks the active locale catalog first, so community and future language packs can add `board.<CODE>.name` entries without changing gameplay data.
- Spanish remains the source fallback for locales without a reviewed translation. Board names and descriptions have English presentation coverage; card copy and rule/event prose have separate coverage described below. Do not treat the entire board experience as fully localized for every locale.

## Board descriptions and decision panels

- English descriptions now cover all 57 stable board tile codes through `CommonspolyBoardText.Description`.
- The Bureaucracy and Tragedy of the Commons selection lists display each candidate tile's localized description as supporting context.
- Custom locale catalogs can override any entry with `board.<CODE>.description`; otherwise the source Spanish description is retained for unsupported languages.
- Tile descriptions are presentation copy only. No gameplay effect, cost, eligibility rule or board coordinate is changed by localization.

## Board and tutorial localization regression coverage

- The English board presentation catalog contains a name and description for each of the 57 stable board tile codes.
- Editor regression coverage iterates the authoritative `BoardTileCatalog` and checks that every tile resolves a non-empty English name and description, with explicit assertions for the start tile and an inalienable common good.
- The built-in Spanish and English catalogs contain title and body entries for all seven tutorial sections; editor regression coverage checks both locales and representative first/last section titles.
- These checks protect presentation coverage only. They do not alter tile IDs, coordinates, categories, effects, movement, or tutorial/gameplay rules.
- The tests are committed but still require execution in the Unity Editor Test Runner; no passing runtime test result is claimed.

## Full HUD, main-menu and online-lobby key coverage

- Added an editor regression test covering all 184 distinct literal localization keys currently used through `L(key, fallback)` in `CommonspolyHudView`, `CommonspolyMainMenuView` and `CommonspolyOnlineLobbyView`.
- The test resolves every key in both built-in locales (`es` and `en`) and fails if a translation is empty or the raw key is shown to the player.
- A static source audit found no missing built-in Spanish or English catalog entries for those 184 calls at the time of this commit.
- Dynamic values such as room identifiers, player aliases, action IDs and backend rejection reasons are data rather than static catalog keys. They still need separate review for user-facing wording and error-code presentation.
- This test is committed but has not yet been run in the Unity Editor Test Runner.

## Spanish HUD catalog completion pass

- A static audit compared all 111 literal localization calls in `CommonspolyHudView` against the built-in Spanish and English catalogs.
- The English catalog already covered all 111 keys. Four Spanish entries were missing and have now been added: participant occupation and regeneration labels, the public-goods label, and the selected-goods suffix used by the Tragedy of the Commons decision.
- Editor regression assertions cover all four entries. The audit is scoped to literal `L(key, fallback)` calls in the HUD; it is not a complete audit of every dynamic string in every presentation component.
- The changes affect display copy only and do not change game rules, values, or action handling.

## Card localization status

- The base catalog contains 20 global cards and 24 situation cards (44 total).
- `CommonspolyCardText` supplies English titles and descriptions for all 44 cards, plus situation-card impact text. The HUD resolves these through `CommonspolyLocalization.CardText` at display time.
- Community translation packs can override individual fields with keys in the form `card.<CARD_ID>.<field>`, where field is `title`, `description` or `impact`.
- Spanish remains the source copy and fallback. Global-card quote fields are not currently displayed in the decision panel and have not yet been migrated into the English presentation catalog.
- Card IDs, conditions, numeric values, triggers and gameplay effects are unchanged. Translation data is presentation-only.

## Dynamic crisis and weather localization

- `CommonspolyEnvironmentalText` provides English presentation titles and descriptions for all 6 crisis templates and all 5 dynamic weather templates.
- Board event reveals, active-event plaque titles, and HUD event-history titles now resolve through this presentation layer. The Spanish source text remains the fallback.
- Weather alert copy is composed at presentation time; event IDs, severity, affected goods/tiles, duration, unlock-cost modifiers, resource-yield modifiers and scheduling remain unchanged in Core.
- Community catalogs may override crisis strings with `crisis.<CRISIS_ID>.title` and `crisis.<CRISIS_ID>.description`, and weather strings with `weather.<kind>.title` and `weather.<kind>.description` (kind: drought, torrentialrain, heatwave, frostwave, solarbloom).
- This covers event titles and descriptions, not every weather label, severity label, history category or rules explanation. Those remain part of the remaining localization work.


## Environmental status and history labels

- Severity, lifecycle, affected-goods/tiles labels, active-state plaques and event-history categories now pass through `CommonspolyEnvironmentalText.Ui`.
- English fallbacks are supplied for these presentation labels; Spanish remains the source fallback. Translation packs can override keys such as `environment.crisis.critical`, `environment.weather.hazard`, `environment.tiles`, `environment.goods`, and `history.weather.started`.
- This migration changes display strings only. Severity evaluation, event duration, affected targets and event lifecycle are unchanged.


## Community panel and player-decision localization

- The HUD community panel now resolves participant labels, player indicators, resource-state totals, commoning progress and neighborhood quorum through localization keys.
- The decision center now localizes action titles, explanatory copy and primary action labels for global cards, neighborhood votes, resource commoning, bureaucracy, crowdfunding, Tragedy of the Commons, Agora decisions and solidarity rescues.
- Decision headings and the tile-decision phase also use the catalog.
- English starter entries are included; Spanish source strings remain the fallback. Other locale packs can override each `hud.*` and `action.*` key independently.
- No action callback, eligibility condition, resource amount, turn sequence or gameplay rule was changed.


## Shared HUD labels and game phases

- Good-state labels in the event history, the shared PASS action, cooperative-game subtitle and all primary game-phase labels now resolve through localization keys.
- English starter translations are included; all values remain overrideable through locale catalogs.


## HUD navigation and live status labels

- Mobile navigation tabs, end-of-match heading, impact heading and the roll-dice action now resolve through localization keys.
- The top-bar mode, difficulty and ruleset values use locale-key lookups, preserving the enum text as a safe fallback until a reviewed translation is supplied.
- Active crisis/weather summaries and current weather intensity use locale-aware formatting, including number formatting through the selected culture.
- English starter strings were added for these labels and summary templates. This is a partial HUD migration; remaining participant-specific dynamic phrases, result details, camera hints and other rule copy still require catalog coverage.


## History entries and desktop control hints

- Match start, round start/progression, good-state transformation and new-round history headings now resolve through localization keys.
- The desktop keyboard, controller and camera guidance is now catalog-driven instead of embedded directly in the HUD.
- Spanish and English starter entries are included. The game result enum/details and other dynamic participant-specific descriptions still need complete translation coverage.


## Result and participant enum labels

- End-of-match result categories (no result, collective victory, draw and defeat) now use localized catalog keys.
- Participant control type distinguishes a human person from AI in the active-player and participant panels.
- Good categories used in Agora decisions and remaining phase fallback labels now resolve through the locale catalog.
- Spanish and English starter entries are provided. Dynamic result details remain authored by game rules and require a separate message-key/parameter migration; they are not assumed translated by this enum pass.


## End-of-match details and participant indicators

- The HUD now generates localized end-of-match explanations from the authoritative result category and current board state, covering collective victory, social draw and defeat with the remaining private-goods count. This avoids displaying the Core's Spanish-authored detail sentence when English is selected.
- Compact participant indicators now use locale keys for wellbeing, legitimacy and reputation abbreviations.
- Difficulty and ruleset enum values now have Spanish and English catalog entries. Gameplay result evaluation, counts, rulesets and difficulty behavior are unchanged.


## Localized environmental message templates

- Crisis and weather history details now use parameterized templates for event names and remaining turns rather than concatenating translated fragments.
- Active crisis/weather plaques and affected-tile/good summaries use complete message templates, allowing translators to reorder words and values for their language.
- Templates are formatted with the selected locale culture. These changes affect presentation only; event state, remaining-turn counters and affected targets are unchanged.


## Online lobby and difficulty selector localization

- The online lobby now routes public-room empty states, join actions, room-code labels, readiness changes, connection outcomes and action errors through localization keys.
- Main menu and online lobby difficulty choices now display localized labels in Spanish and English while preserving the same internal difficulty enum values.
- English difficulty labels are presentation-only; the selected mode continues to map to the original game rules.


## Card and dynamic-template regression checks

- Editor regression coverage asserts the expected 44 English card entries, checks the expected field count for a global card and a situation card, and verifies unknown card IDs do not report translations.
- Environmental message-template coverage verifies that a registered regional catalog override is used and that numeric parameters are formatted with the selected locale culture.
- These tests validate presentation data and formatting only; they do not prove native-speaker review or replace full UI localization QA. They are committed but have not yet been executed in Unity Editor.

## Card translation coverage checks

- The reviewed English card copy currently covers all 44 base card IDs.
- The 20 global cards expose two presentation fields each (title, description); the 24 situation cards expose three (title, description, impact).
- CommonspolyCardText.HasEnglishTranslation(cardId, field) and EnglishFieldCount(cardId) provide deterministic coverage checks for future editor validation and translation-pack QA.
- The HUD requests only fields displayed for each card type. These helpers do not change card effects, triggers, IDs, or numeric values.
- Accessibility labels currently have translation keys in the built-in catalogs; configurable text scaling and high-contrast rendering remain separate implementation work and are not claimed as complete.


## Runtime accessibility controls

- `CommonspolyAccessibility` centralizes persistent text-scale (85%–150%) and high-contrast preferences in PlayerPrefs so they are shared across scenes.
- The main menu exposes controls to change text scale and high contrast. The HUD exposes the same controls during play; the online lobby, labels, buttons and input selectors consume the saved preferences.
- High contrast changes the menu/lobby/HUD surfaces to black, text to white, and primary buttons to a yellow/black combination. HUD and lobby panels/cards use the same preference.
- Menu and lobby buttons now expose visible yellow focus outlines; HUD buttons retain their focus indicator and keyboard/controller traversal. The pause icon has a localized tooltip.
- The main menu now uses a vertical scroll container on compact screens. The lobby already uses a vertical scroll view; all three UI screens retain visible focus treatment on actionable buttons.
- Text scaling is applied to labels, buttons and key selectors/input fields; it does not yet scale every 3D board label or every platform-native overlay.
- These are initial UI accessibility options, not a complete accessibility system. Configurable font families, color-blind palettes, full screen-reader semantics, subtitle controls, complete touch target review and mirrored RTL layout remain future work.
- Keyboard/controller focus behavior still needs end-to-end validation with actual devices and platform builds.
- Editor tests were added for text-scale increments, 85%/150% clamping and high-contrast preference toggling. They are committed but have not yet been executed in the Unity Editor.


## Localization resolver regression tests

- `CommonspolyLocalizationTests` adds Unity Editor regression coverage for built-in Spanish/English starter keys, exact-locale and parent-locale lookup, Spanish default fallback, caller fallback/key fallback, underscore-to-hyphen locale normalization, right-to-left metadata, optional preference persistence, and locale-aware parameter formatting.
- The tests register isolated `qa` and `fr-FR` catalogs at runtime; they do not edit built-in translations or gameplay data.
- These are committed test cases, not a passing test report. They still require execution in the Unity Editor/Test Runner on the declared Unity version.


## Player-facing online error messages

- Online-lobby rejection codes and exception details are no longer inserted directly into player-facing status text.
- `CommonspolyNetworkErrorText` groups known diagnostics into localized categories (connection, authentication, room state, full room, permissions, selection and invalid input), with a safe generic fallback for unknown codes.
- Raw diagnostic details remain available through the existing `LobbyError` event for logging and troubleshooting.
- Action-rejection status copy is localized and does not expose action IDs or backend reason codes.
- Editor regression tests cover representative Spanish and English mappings and verify that unknown backend details are not shown to players. They are committed source tests and have not yet been executed in Unity Editor.


## Dynamic HUD enum and character identity coverage

- A new Editor regression test checks every runtime HUD label key used for game modes, difficulty levels, rulesets, results, player controllers, good categories and phase states in both Spanish and English.
- The same test asserts that the eight official character IDs and proper names remain stable and are not translated as enum labels.
- This guards the dynamic HUD lookup path (`GetEnumLabel`) against exposing raw enum identifiers when new states are introduced. The test is committed but still requires execution in Unity Editor.


## Playable character ability localization

- The community HUD now displays each participant's special-ability title and concise effect summary beneath their identity.
- `CommonspolyCharacterText` resolves stable character-ID keys (`character.<id>.bonus.title` and `character.<id>.bonus.short`) so translation packs can override each field without changing character identity or gameplay data.
- Reviewed English starter copy covers all eight official character abilities. Spanish continues to use the canonical source text from `OfficialCharacterCatalog`.
- Editor regression coverage checks that all eight English titles and summaries resolve, no raw key is shown, and Spanish output matches the source catalog. These tests are committed source coverage and have not yet been run in Unity Editor.
- Biographies, identity descriptions and full ability explanations are not yet displayed in the HUD; they remain a separate localization and character-profile presentation task.


## Character profiles and complete ability explanations

- The active participant card now displays the character's biography and complete special-ability explanation, in addition to the concise ability summary shown for all participants.
- `CommonspolyCharacterText` exposes biography and full ability-description lookup using stable character-ID keys: `character.<id>.biography` and `character.<id>.bonus.description`.
- English starter translations cover all eight official biographies and full ability descriptions. Spanish falls back to the canonical source fields in `OfficialCharacterCatalog`.
- Regression tests check that all eight English biographies and descriptions resolve and that Spanish matches the original source strings exactly.
- The English copy is a translation of the existing game text, not new character lore. No character stats, bonus IDs, rules, or effects have been changed.
- These Editor tests are committed source coverage only; execution in Unity Editor and native-language review remain pending.


## Dynamic match history and result fallback

- History round markers now use localized, parameterized templates (history.entry.round) instead of a hard-coded single-letter prefix.
- Good-state transformation details use a complete localized template (history.good.transformed.detail), so translators can reorder the tile name and previous/new states.
- The end-of-match HUD no longer exposes the Core's Spanish-authored ResultDetails string for an unrecognized result category; it uses the localized safe fallback hud.result.details.unavailable.
- Spanish and English catalog regression coverage checks the round and transformation templates and the result fallback. This is presentation-only; result evaluation and board state are unchanged.
- The committed tests still require execution in the Unity Editor Test Runner. Existing history entries are captured as display strings, so entries already recorded before changing the language retain the language in which they were created; rebuilding history from semantic event records is a separate improvement.


## Dynamic turn and action presentation localization

- HUD participant positions and detention summaries, player-skill summaries, resource counts, speculator locations, neighborhood vote counters, crowdfunding choices, rescue options, bureaucracy targets and Tragedy selection progress now use parameterized catalog templates instead of concatenated Spanish fragments.
- The neighborhood-space referendum uses its stable `I18nKey` (`nd_referendum`) to resolve a localized title and description without changing its rules or state identifier.
- Session-owned status messages and selected common Core validation/result messages are routed through `CommonspolySessionStatusText`; host rejection and transport/receipt errors use safe localized summaries instead of displaying raw backend codes.
- Dynamic movement/dice summaries, detention skips, commonization and public-good transformations, crowdfunding donations, Tragedy outcomes and neighborhood-vote results are now translated through parameterized patterns. The three official character transformation bonus notes are mapped separately.
- History round highlighting now checks the localized round marker rather than assuming every language begins with the letter “R”.
- Spanish and English catalog entries and Editor regression tests cover the new dynamic templates and selected status mappings. The tests remain unexecuted until opened in Unity.
- **Known remaining gap:** the adapter intentionally covers a selected set of high-frequency result patterns, but it still relies on matching the current Spanish source wording. Other Core outcomes, climate/card-effect narratives, and bonus messages outside the three mapped character abilities can remain in Spanish. The durable follow-up is to give Core result types stable message identifiers and structured parameters, then let presentation catalogs render them without parsing prose. Legacy IMGUI diagnostic text is also not fully localized.


## Structured resource-result messages

- Resource transformations and bureaucracy publicization now return stable `MessageKey` identifiers with invariant, serialized argument values alongside the legacy Spanish `Message` fallback.
- The turn coordinator carries those identifiers and arguments into `TurnFlowResult`; `CommonspolyGameSession` retains them with the status, clearing structured metadata whenever a later plain status replaces it.
- The HUD renders the structured result through the active locale. Tile references travel as stable numeric IDs and resolve through `CommonspolyBoardText`, so translated board names are used without putting UI text into the Core rules.
- Character commonization bonuses travel as translation-key arguments. Passing a resource decision also has a stable message key.
- Editor regression tests cover the resource result payload, end-to-end propagation through the turn coordinator, bureaucracy transformation, localized board names and the character bonus key. They are source tests only; they have not been executed in Unity Editor.
- Legacy `Message` remains populated for existing consumers and diagnostics. Other Core action results (for example crowdfunding, referendum voting, dice movement and several special-tile outcomes) still need the same structured-message migration.


## Structured social-action, referendum and movement outcomes

- Crowdfunding donations and Tragedy of the Commons resolutions now emit stable message keys and invariant argument arrays from Core rules; the turn coordinator propagates those values to the HUD session.
- Neighborhood referendum vote results emit separate standard/quorum message keys. The player's reputation tier travels as a stable tier ID and is localized only in the presentation layer.
- Dice movement results use stable keys for normal movement and entry into the Central Agora, with die value and destination passed as arguments.
- Session status now retains structured metadata for both direct movement actions and neighborhood referendum votes. Existing Spanish `Message` text remains available as a fallback for older callers.
- Editor regression tests cover crowdfunding, Tragedy, referendum tier labels and movement summaries in English. These tests have not been run in Unity Editor.


## Structured global and situation-card effect messages

- All 20 global cards and 24 situation cards now expose stable effect-message keys in the form `game.card.effect.<CARD_ID>.<OUTCOME>`.
- Card-effect parameters are serialized in explicit call order using invariant values, while the existing Spanish `Message` text remains available as a backward-compatible fallback.
- The card runtime and turn coordinator carry the key and ordered arguments into the session status; the presentation layer formats the result with the active locale.
- English starter catalog entries cover every registered effect branch, including conditional outcomes. Spanish keeps the canonical rule text as the fallback; other locale packs can override the same stable keys.
- This migration changes only result presentation. Card IDs, conditions, numerical effects, random behavior and turn progression are unchanged.
- Editor regression tests cover full English key coverage and the global/situation card propagation paths. They are committed source tests and have not yet been executed in Unity Editor.



### Card-effect argument accuracy audit

- The resistance-fund situation card now reports its actual capped Wellbeing cost as a structured argument. At the minimum Wellbeing value the rule deducts zero, and both the legacy Spanish fallback and localized English template now display that zero accurately.
- The effect's calculation, minimum stat floor, Legitimacy reward, card identity and turn flow are unchanged.
- An Editor regression test covers the minimum-Wellbeing case and verifies the structured argument and English rendering. It is committed source coverage; Unity Editor execution remains pending.

## Structured special-tile landing messages

- Automatic tile-landing effects and pending special-tile decisions now return stable `game.tile.*` keys instead of relying on Spanish-only display strings.
- Keys cover START bonuses, Assembly, private Bank, Casino, Detention Center, inalienable commons, common-resource rewards, resource decisions, Bureaucracy/Crowdfunding prompts and Tragedy prompts.
- Dynamic values travel as explicit arguments. Common-resource outcomes carry the stable tile ID, which resolves to the selected locale's board-tile name in presentation; resource decisions carry a good-state ID that resolves through the catalog.
- The turn coordinator preserves landing message metadata whether the landing ends the current turn or opens a pending choice.
- English and Spanish built-in entries cover all migrated tile outcomes. Gameplay values and landing/decision flow are unchanged.
- Editor tests cover catalog completeness and representative START, Bank and Common Good outcomes. They remain unexecuted until run in Unity Editor.

## Semantic environmental history entries

- Crisis and dynamic-weather history now stores stable event identifiers, event kind, round and remaining-turn values rather than freezing a translated title and sentence when the event is first recorded.
- The HUD resolves the lifecycle heading, crisis/weather title and parameterized detail when the history is displayed. Existing history entries can therefore be rendered again after the player changes locale.
- Crisis identity is compared by stable crisis ID; weather identity is compared by the event ID. This avoids treating a translation change as a new environmental event.
- Literal history entries for other gameplay events continue to use their existing presentation text. This pass specifically makes crisis and weather history locale-switch-safe.
- Editor regression tests cover Spanish-to-English re-rendering for a crisis start and a weather-event end. They are committed source tests and have not yet been executed in Unity Editor.
- No random-state consumption, event scheduling, duration, severity, affected tile, resource modifier, turn order or other gameplay rule is changed.

## Structured crisis and dynamic-weather lifecycle notices

- Crisis and weather rule results now expose stable lifecycle keys for event activation and expiration: `game.crisis.started`, `game.crisis.ended`, `game.weather.started` and `game.weather.ended`.
- Crisis notices carry the stable crisis ID, canonical Spanish title fallback and remaining-turn count. Weather notices carry the stable weather kind, title fallback, affected tile IDs, remaining turns and the unlock-cost/yield changes.
- `TurnCycleRules` collects both event notices in deterministic order (crisis, then weather), including when both events change during the same turn transition. The random generator is consumed exactly as before; notice creation does not draw random values.
- `GameTurnCoordinator` transports secondary notices alongside the main turn/landing result. The session retains them and the HUD resolves them using the active catalog, including localized affected-tile names.
- Built-in Spanish and English strings cover the four lifecycle notices. Other locale packs can override the same keys without changing event IDs or mechanics.
- Editor regression cases cover crisis/weather expiry, simultaneous lifecycle changes through the turn coordinator, catalog coverage and Spanish/English presentation. These are committed source tests, not executed Unity test results.
- This migration does not change crisis/weather probability, cooldown, event selection, duration, severity, affected tiles, numerical modifiers, turn order or deterministic random-state progression.
## Weather condition and situation-card climate presentation

- The five baseline weather conditions (rain, snow, sunny, drought and temperate) now have localized titles and descriptions in the presentation layer. The HUD uses the localized title for the atmosphere summary, exposes the full ecological balance and condition description as a tooltip, and displays a climate/crisis card in the scrollable community panel for touch and desktop players.
- Generic weather balance text uses localized templates with the common-environmental-goods count and total. Crisis and dynamic-event titles/descriptions continue to use their stable crisis IDs or weather kinds.
- Weather alerts now resolve affected tile IDs through `CommonspolyBoardText` and affected good categories through the locale catalog. The 3D event reveal, tile highlights and active-event plaque use localized labels, affected-target names and lifecycle templates rather than concatenating the Spanish source names.
- Situation-card climate modifiers now emit secondary structured notices for favorable weather, resilience and partial mitigation. These notices travel through `CardEffectResult`, `CardRuntimeRules`, `GameTurnCoordinator` and the session into the HUD, alongside the base card outcome.
- The legacy Spanish `Message` suffix remains for older consumers; the current HUD uses the new localized notice to avoid silently omitting the climate explanation when the card's main outcome is rendered from its structured key.
- Editor regression tests cover the five weather conditions, localized tile names in weather alerts, structured card climate notices and propagation through the coordinator. These tests are committed source coverage only and have not yet been executed in Unity Editor.
- Adverse situation-card weather now has explicit source-level regression coverage for both deterministic branches: resilience preserves the positive Wellbeing gain, while partial mitigation reduces it by one; both notices are checked in Spanish and English. The test uses fixed PRNG seeds and does not alter random consumption or gameplay rules.
- The weather classification, situation-card bonus/mitigation logic and random draw count are unchanged by this presentation migration.

## Structured neighborhood referendum validation and lifecycle messages

- Neighborhood referendum validation failures now expose stable status keys for missing game state, missing referendum, invalid active participant, voting away from an enabled polling station and duplicate votes. Legacy Spanish messages remain populated for existing callers.
- The session routes referendum creation, arrival at a polling station, successful bot votes and rejected local/online votes through structured status metadata. The HUD resolves those statuses from the active locale instead of depending on exact matching of Spanish sentences.
- Existing Spanish and English catalog entries are reused; no new translation IDs or gameplay-facing strings are embedded in the Core rules.
- Editor regression tests cover the validation error-code/key mapping and Spanish/English rendering of failure and lifecycle statuses. They are committed source tests only and have not yet been executed in Unity Editor.
- Vote weight, trust accumulation, quorum thresholds, participant rewards, common-good conversion, vote eligibility and turn progression are unchanged.


## Semantic reputation-history reasons

- Reputation history entries now preserve a stable reason key and invariant argument array alongside the original Spanish reason text. The neighborhood-referendum reward uses `reputation.reason.neighborhood_vote`.
- `CommonspolyReputationText.LocalizeReason` resolves the reason using the active locale when history is displayed, so changing language does not freeze newly recorded referendum reasons in Spanish.
- The original `Reason` field remains populated as a backward-compatible fallback for older entries and consumers. Existing serialized events with no key continue to show their saved reason.
- Editor regression coverage checks Spanish/English re-rendering and the legacy fallback. The test is committed source coverage and has not yet been executed in Unity Editor.
- Reputation gain, event ordering, history retention, tier thresholds and voting rewards are unchanged.


## Reputation history in the in-game event log

- The event-history overlay now includes a separate Neighborhood Reputation History section sourced from each participant's `ReputationHistory`.
- Entries show participant, round, signed reputation delta and a reason resolved through `CommonspolyReputationText` at render time. The newest rounds are listed first, with a 40-entry display cap.
- Section labels, empty state and entry template are localized in Spanish and English. Changing locale rebuilds the HUD and re-renders semantic reason keys without rewriting stored history.
- This is a presentation-only addition: it does not change reputation scoring, event persistence, or turn flow. Editor regression coverage checks both locale catalogs and entry formatting; Unity Editor execution remains pending.

## Semantic Agora reputation-history reasons

- Reputation events produced by sustaining the Central Agora assembly and completing the collective uprising now store stable reason keys: `reputation.reason.agora_stay` and `reputation.reason.agora_insurrection`.
- Spanish and English catalogs provide the display text, resolved when the reputation history is rendered. Existing reason strings remain as backward-compatible fallbacks for older events and consumers.
- Editor regression coverage checks both reasons in Spanish and English after changing the active locale.
- Reputation deltas (+1 for sustaining the assembly and +3 for the collective uprising), round values, player movement, category conversion and turn progression are unchanged. The tests are committed source coverage only and have not yet been executed in Unity Editor.

## Semantic solidarity-rescue reputation reason

- Both rescue paths (the rescue after the speculator turn and the proactive in-turn rescue) now store `reputation.reason.solidarity_rescue` with the rescued participant's name as an argument.
- Spanish and English catalogs render the same reason dynamically; legacy Spanish reason text remains stored as a fallback for older consumers.
- Editor regression coverage checks the stable key and the localized name in both rescue paths, including a locale switch.
- Rescue costs, refunds, +4 Neighborhood Reputation, detention state changes, and turn phases are unchanged. Unity Editor execution remains pending.

## Semantic player and round transition notices

- The turn coordinator now preserves the structured primary notice from `AdvancePlayer` as a secondary notice whenever a landing or decision message remains the main status. This makes the next-player transition and the speculator-phase summary visible together with the action outcome.
- The presentation layer resolves `game.turn.next_player`, `game.speculators.turn.rescue_pending` and `game.speculators.turn.round_ready` using the active Spanish or English catalog.
- The existing `game.turn.round_started` key remains the main status when the next round begins and continues to use its parameterized round number.
- Notice order is deterministic: the action result remains first, followed by the turn/speculator transition, then any crisis and weather lifecycle notices. No turn order, action count, random-state consumption, or round progression is changed.
- Editor regression coverage checks locale switching and verifies that the coordinator does not discard the next-player notice. These tests are committed source tests and have not yet been executed in Unity Editor.

## Card draw status messages

- Drawing a global card or a situation card now emits a semantic status key (`game.card.global.drawn` / `game.card.situation.drawn`) rather than relying only on Spanish display text.
- Spanish and English catalogs provide the corresponding pending-application / pending-resolution messages. Existing card effects continue to use their per-card outcome keys and invariant arguments.
- The draw still consumes the same deterministic deck/RNG state and enters the same game phase; only presentation metadata is added.
- Editor regression coverage verifies both draw flows and both locales. The tests have not yet been run in Unity Editor.


## Global-card application and HUD outcome propagation

- The global-card regression path now checks the complete draw-to-apply flow: the pending card is acknowledged, its stable card ID and structured outcome key/arguments are retained, and the match returns to the player-turn-ready phase.
- The test renders the resulting status through the same session-status localization adapter used by the HUD in Spanish and English. Spanish retains the canonical rule message as its fallback; English must resolve the matching catalog template instead of exposing Spanish source text.
- This is presentation and regression coverage only. Card selection, effect calculations, deck cursor, deterministic RNG state, and phase transitions are not modified. The Editor test is committed source coverage and still requires execution in Unity Editor.


## Complete English card-face coverage

- The card-presentation regression now iterates the live global and situation card catalogs rather than checking only representative IDs.
- Every global card must provide English title and description; every situation card must provide English title, description, and impact text. The test also checks that the resolved English strings are non-empty and that catalog size matches the reviewed translation set (44 cards).
- This protects the card reveal and decision panels from silently falling back to Spanish when new cards are added. It is a source-level Editor test; Unity Editor execution remains pending.

## Conditional global-card outcome regression coverage

- Added an Editor regression that drives both sides of every conditional global-card branch: climate shelters, open science, debt audit, shared water, right to the city, predatory tourism and the resilience fund.
- Each case asserts the exact structured outcome key and verifies that the English HUD adapter renders the corresponding catalog entry instead of the Spanish fallback.
- The test also makes the current contract explicit: global-card effects do not currently emit secondary notices. Situation-card climate notices remain a separate, already-covered path.
- Test fixtures alter only their in-memory game state to reach each condition; no production rule, numerical effect, card identity, deck order or random-state behavior is changed.
- This is committed Editor test source. It has not been executed in Unity Editor; compile and Test Runner verification remain pending.

## Situation-card conditional branches and HUD handoff

- Added end-to-end coordinator/HUD localization coverage for both sit_redada branches (noCitizen and citizen) and both sit_brecha_digital branches (highShare and lowShare).
- Added formatted-argument checks for the resistance-fund card at minimum Wellness (zero actual cost) and above minimum, plus the two rent-speculation loss values. These assertions protect the numeric arguments from being replaced by hard-coded display text.
- Strengthened the expanded-rules weather-notice flow: the favorable climate notice is now checked after it survives card runtime and turn coordination, and is rendered in both Spanish and English through the same notice adapter used by the HUD.
- No production rule code or RNG behavior changed. The additions are Editor test source and documentation; execution in Unity Editor remains pending.

## Turn-cycle and round-20 parity audit

- Compared the Unity turn/round flow against the original `checkEndGameConditions` and `advanceToNextTurn` implementation.
- `TurnCycleRules.AdvancePlayer` now rejects a negative or out-of-range `ActivePlayerIndex` with `INVALID_ACTIVE_PLAYER` before advancing dynamic events or invoking the speculator phase. This prevents malformed state from being treated as the end of the player sequence and preserves the source state on rejection.
- Editor regression cases cover both invalid index boundaries and verify that phase, round, random state and player index remain unchanged.
- End-to-end round-20 tests now exercise the actual round-transition entry point: all-common goods produce community victory; no private goods with public goods remaining produce a draw; remaining private goods produce defeat. Each case verifies that the match ends while still recorded as round 20, without drawing a round-21 global card.
- The original rule ordering is preserved: community victory is evaluated before the 20-round timeout. No player order, card draw, numerical effect or random-state behavior is changed for valid states.
- These are committed Unity Editor test sources; they have not been executed in Unity Editor. Compilation and Test Runner verification remain pending.

## Speculator-turn parity audit

- Compared `SpeculatorTurnRules.Execute` with the original `runSpeculatorsTurn` and `getSpeculatorTilePressureChance` implementation.
- Confirmed parity for the core standard-mode sequence: one 1d6 movement per speculator, only one isolated-player attack per wave, mutual protection when at least two players share the landing tile, detention probability and duration by difficulty, and resource pressure only when no player is present.
- Confirmed standard tile-pressure probabilities against the original helper: Mad Max 0.32, Comunlandia 0.14, and En Transición/default 0.22. Probability Sandbox overrides remain outside the production rules port, as documented in the Unity rules class.
- Added deterministic Editor regression coverage for mutual protection, the one-attack-per-wave limit, detention and rescue-phase entry, Common → Public vandalism, and Public → Private speculative purchase. Tests also assert that rule execution does not mutate the source state.
- No production speculator behavior or probabilities were changed in this pass; the work adds parity evidence and regression tests.
- These are committed Unity Editor test sources and have not been executed in Unity Editor. Compilation and Test Runner verification remain pending.


## Detention rescue parity audit

- The source game offers a solidarity rescue only from another participant who is not detained and can pay the full bail while retaining at least 1 Wellness.
- Bail is charged per remaining detention round. In the Official ruleset the base rate is 2 Wellness per round. In Expanded, the victim's citizenship/social-class base rate is 1 or 2; the rescuer's reputation tier adjusts the rate by -1, 0, or +1, with a floor of 1.
- A successful rescue grants +4 Neighborhood Reputation. The participant with ID `carolina` receives the +1 Wellness care-network refund after paying bail.
- A rescue during the speculator phase clears the pending rescue and advances to round transition. A proactive rescue during the rescuer's own regular turn keeps that turn active.
- Detention duration is decremented when the detained participant reaches their own turn: if more than one round remains, they lose the turn and the counter decreases; otherwise they are released before acting.
- Unity validation now rejects a detained rescuer and a target with no remaining detention rounds, matching the source modal's eligibility constraints and preventing zero-cost malformed rescues.
- Regression coverage is in `Tests/Editor/DetentionRescueRulesTests.cs`. These tests were added as source; they have not been executed in the Unity Editor in this workflow.

- The detention countdown tests also cover the skipped-turn path and release before movement when the final detention round has elapsed. The skipped-turn notice now captures the detained participant's remaining rounds before advancing the active-player index, so it cannot accidentally display the next participant's detention counter.


## Round transition and terminal-state audit

- The original `startNextRound` checks community victory first, then evaluates the 20-round limit, and only after that draws the next Global Card. The Unity port preserves this order: round 21 is never entered and no Global Card is consumed for a terminal result.
- A normal round transition increments the round once, resets the active player to index 0, clears the previous dice roll, and draws exactly one Global Card from the deterministic no-repeat queue. Acknowledging that card clears the pending ID and starts the first player turn.
- The round transition now rejects unresolved detention rescue, Agora vote, situation card, or Global Card state. This prevents a malformed or prematurely advanced state from carrying a pending decision into the next round.
- With no speculators, the last player's completed turn proceeds directly to `RoundTransition`; the empty speculator pass consumes no random values under the Official ruleset.
- Regression coverage is in `Tests/Editor/RoundTransitionParityTests.cs`; `GameEndParityTests.cs` additionally checks that round-20 terminal evaluation does not consume RNG or advance the Global Card deck. These tests are committed as source and have not been executed in Unity Editor.
