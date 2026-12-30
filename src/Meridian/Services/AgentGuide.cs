namespace Meridian.Services;

/// <summary>What an agent is told about writing themes and widgets.</summary>
public static class AgentGuide
{
    public static readonly (string Name, string About, bool Needed)[] Colours =
    [
        ("background", "The ground of windows and panels.", true),
        ("text", "Text on it.", true),
        ("accent", "The one colour that stands out: what is chosen, filled buttons, charts.", true),
        ("panel", "Panels and widgets, when not the background.", false),
        ("raised", "Buttons and what lies on a panel.", false),
        ("border", "Lines and frames.", false),
        ("mutedText", "Second-rank text.", false),
        ("field", "Inside text fields.", false),
        ("error", "What went wrong.", false),
        ("success", "What went well.", false),
        ("warning", "What needs care.", false),
        ("highlight", "Behind the row or icon that is chosen.", false),
        ("highlightText", "Text on the highlight.", false),
        ("titleBar", "The strip with a panel's or widget's title; without it there is no strip.", false),
        ("titleText", "Text on that strip.", false),
        ("bar", "The bar with the apps and the clock.", false),
        ("barText", "Text on the bar.", false),
        ("barAccent", "What stands out on the bar.", false),
        ("desktop", "The ground of the wallpaper.", false),
        ("desktopLines", "What is drawn on the wallpaper.", false),
    ];

    public static string Theme { get; } = $$"""
        # A Meridian theme

        One JSON object. Colours are "#rrggbb". Only id, name, background, text and accent are needed; the rest follows from them.

        {{string.Join("\n", Colours.Select(static colour => $"- {colour.Name}: {colour.About}{(colour.Needed ? " Needed." : "")}"))}}
        - font, figureFont: names of fonts that are on this computer. Leave them out when unsure.
        - corners (0 to 12), frameWidth (1 to 3), chiselled (raised and sunken edges, as in the nineties)
        - floatingBar, barHeight (40 to 64), appsInMiddle, namesWindows, startLabel (at most 12 letters)
        - icons: original, tinted (in the accent) or black-and-white
        - drawing, the theme's own wallpaper: plain, globe, map, hills or ridges

        Example:
        {"id":"rooibos","name":"Rooibos","about":"Warm paper and red bush","background":"#f4ebe0","text":"#3b2118","accent":"#a63d1f","bar":"#3b2118","corners":4,"drawing":"ridges"}

        How to work
        1. To change a theme, get_theme, change what was asked and leave the rest. To begin from one that Meridian comes with, get_theme it and give it a new id and name.
        2. preview_theme, and look at the picture: can everything be read, does the accent stand out, is it what was asked for?
        3. save_theme, with use true when the person wants it now.
        Text that would be hard to read is made darker or lighter by itself; the answer says so.
        A few colours that belong together and one accent look better than many.
        """;

    public static string Widget { get; } = $$$"""
        # A Meridian widget

        One JSON object that describes the widget. It is not a program: there is no HTML or script. Meridian draws it in the person's theme, so there are no free colours or fonts.

        - id, name; width (160 to 640), height (72 to 720), showName
        - values: what the controls hold, with what they start as, such as {"amount": 100, "from": "USD"}. What the person fills in is kept.
        - sources: at most 6 of {"name", "url", "everyMinutes"}. The url is https and answers with JSON, without a key or sign-in. The site's name is written out in full; {names} of values can follow in the path or query. The answer is read by the source's name, as in rates.date. A widget may ask 60 times an hour. The site is named at the foot of the widget by itself.
        - view: the parts from top to bottom.

        ## Parts
        Every part has a "type", and may have "when" (a formula: shown only while it is true).
        - text: "text"; "size" caption, small, lead, heading, title or display; "bold"; "color" muted, accent, error, success or warning; "align" start, center or end
        - row, column: "children"; "gap". A child of a row may have "share", its part of the width.
        - list: "each" (a formula for a list), "children" drawn for each line, with the names item and index; "most" lines. Only text, button, progress, row, column and divider can be in a list, and no list in a list.
        - number: "label", "value" (the name of a value); "min", "max", "step", "decimals"
        - input: "label", "value"; "placeholder"
        - choice: "label", "value"; "options" (a list, or a formula for one); "optionLabel" (a formula, with the name option)
        - switch: "label", "value"
        - slider: "label", "value", "min", "max"; "step"
        - button: "label"; "set" (values and the formulas they become, such as {"from": "to", "to": "from"}), "open" (an https address), "refresh" (true asks the sources again); "primary"
        - progress: "label", "value" (a formula from 0 to 1)
        - chart: "label" (what it answers, such as "Rand per dollar, last 30 days"), "value" (a formula for a list of numbers); "height"
        - divider, space

        ## Formulas
        In "text", "label" of a button, "open" and "url", formulas stand in braces: "{amount * 2} km". In "value", "when", "set", "options" and "optionLabel" the whole text is a formula.
        - 1.5, "text", true, null; + - * / % ^; == != < <= > >=; && || !; a ? b : c; names; answer.field; answer["field"]; list[0]. + joins texts.
        - What isn't known is null, which shows as a dash. Arithmetic with null is null.
        - Functions: {{{string.Join(", ", Formula.Functions)}}}
        - now is the time in seconds.
        - system has readings of this computer: cpu, memory, battery and volume (0 to 1), memory_used_gb, memory_total_gb, download_mbps, upload_mbps, charging, playing_title, playing_artist. Null when not known.

        ## Example
        {"id":"currency","name":"Currency converter","width":300,"height":280,
         "values":{"amount":100,"from":"USD","to":"ZAR"},
         "sources":[
          {"name":"rates","url":"https://api.frankfurter.dev/v1/latest?base={from}","everyMinutes":60},
          {"name":"names","url":"https://api.frankfurter.dev/v1/currencies","everyMinutes":1440}],
         "view":[
          {"type":"number","label":"Amount","value":"amount","min":0,"decimals":2},
          {"type":"row","children":[
           {"type":"choice","label":"From","value":"from","options":"keys(names)","optionLabel":"option + \" \" + names[option]"},
           {"type":"choice","label":"To","value":"to","options":"keys(names)","optionLabel":"option + \" \" + names[option]"}]},
          {"type":"text","size":"title","text":"{format(from == to ? amount : amount * rates.rates[to], 2)} {to}"},
          {"type":"row","children":[
           {"type":"text","size":"caption","color":"muted","share":1,"text":"Rates of {rates.date}"},
           {"type":"button","label":"Swap","set":{"from":"to","to":"from"}}]}]}

        How to work
        1. Find a source that is free, needs no key and answers with JSON over https, and look at what it answers before you write formulas. Known to work: api.frankfurter.dev (exchange rates), api.open-meteo.com (weather by latitude and longitude). Never put made-up figures in a widget; if there is no source, say so.
        2. preview_widget. Look at the picture, the text it shows, whether it fits and whether each source answered, and put right what is wrong.
        3. save_widget. The person can drag it, and take it away from its own menu.
        """;
}
