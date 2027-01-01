namespace Meridian.Ui;

/// <summary>Small pictures in colour for the lines of the menus of 1995 to 2001, drawn here from a few filled shapes.</summary>
public static class MenuIcons
{
    private const uint Edge = 0x34506E, Paper = 0xFFFFFF, Yellow = 0xF6C945, Amber = 0xC8901C, Blue = 0x2F6FD0, Sky = 0x8CC4F4,
        Green = 0x3FA447, Red = 0xD23B2A, Grey = 0xB8BEC8, Dark = 0x4A5260, Brown = 0x8A5A2C;

    private static IconLayer Of(uint color, string path) => new(VectorPath.Parse(path), ColorF.FromRgb(color));

    private static VectorPath Picture(params IconLayer[] layers) => VectorPath.Layered(24, layers);

    private static IconLayer[] Folders =>
    [
        Of(Amber, "M2 4h8l2 3h10v13H2z"), Of(Paper, "M5 7h14v6H5z"), Of(Yellow, "M2 10h20v10H2z"),
    ];

    private static IconLayer[] Sheet =>
    [
        Of(Edge, "M5 2h10l5 5v15H5z"), Of(Paper, "M6.2 3.2h8.3l4.3 4.3v13.3H6.2z"), Of(Grey, "M14 3l5 5h-5z"),
        Of(Blue, "M8 10h9v1.6H8zM8 13.4h9V15H8zM8 16.8h6v1.6H8z"),
    ];

    public static readonly VectorPath Folder = Picture(Folders);
    public static readonly VectorPath Document = Picture(Sheet);
    public static readonly VectorPath Documents = Picture([.. Folders, Of(Edge, "M9 2h9l3 3v10H9z"), Of(Paper, "M10 3h7.500l2.500 2.500v8.500H10z"), Of(Blue, "M11.500 6h6v1.500h-6zM11.500 9h6v1.500h-6z"), Of(Yellow, "M2 12h20v8H2z")]);
    public static readonly VectorPath Photo = Picture(Of(Brown, "M2 4h20v16H2z"), Of(Sky, "M4 6h16v12H4z"), Of(Green, "M4 18v-3l5-5 4 4 3-2 4 4v2z"), Of(Yellow, "M15 7h3v3h-3z"));
    public static readonly VectorPath Music = Picture(Of(Blue, "M9 3l12-2v3L9 6zM9 4h2.500v14H9zM18.500 3H21v13h-2.500z"), Of(Blue, "M7 15a3.500 3.200 0 1 0 0.100 0zM16.500 13a3.500 3.200 0 1 0 0.100 0z"), Of(Sky, "M6 16.500h3v1.500H6zM15.500 14.500h3V16h-3z"));
    public static readonly VectorPath Computer = Picture(Of(Dark, "M2 3h20v14H2z"), Of(Grey, "M3 4h18v12H3z"), Of(Blue, "M4.500 5.500h15v9h-15z"), Of(Sky, "M4.500 5.500h15l-15 6z"), Of(Dark, "M9 17h6l1 3H8z"), Of(Grey, "M5 20h14v2H5z"));
    public static readonly VectorPath Panel = Picture(Of(Edge, "M2 3h20v18H2z"), Of(Paper, "M3.200 6.500h17.600v13.300H3.200z"), Of(Grey, "M5 9h14v1.500H5zM5 13h14v1.500H5zM5 17h14v1.500H5z"), Of(Red, "M7 7.500h3v4.500H7z"), Of(Green, "M14 11.500h3V16h-3z"), Of(Blue, "M9 15.500h3V20H9z"));
    public static readonly VectorPath Settings = Picture(Of(Dark, "M10 1h4l0.500 3.500 2 0.800 2.800-2 2.800 2.800-2 2.800 0.800 2L23 11v4l-3.500 0.500-0.800 2 2 2.800-2.800 2.800-2.800-2-2 0.800L13 23H9l-0.500-3.200-2-0.900-2.800 2-2.500-2.800 2-2.800-0.800-2L0 13V9l3.300-0.500 0.900-2-2-2.800L5 1l2.700 2 2-0.800z"), Of(Grey, "M12 6a6 6 0 1 0 0.100 0z"), Of(Blue, "M12 9a3 3 0 1 0 0.100 0z"));
    public static readonly VectorPath Search = Picture(Of(Brown, "M13 15l2-2 8 8-2 2z"), Of(Edge, "M9.500 1a8.500 8.500 0 1 0 0.100 0z"), Of(Sky, "M9.500 3a6.500 6.500 0 1 0 0.100 0z"), Of(Paper, "M5.500 8.500a4 4 0 0 1 4-4v2a2 2 0 0 0-2 2z"));
    public static readonly VectorPath Run = Picture(Of(Edge, "M2 4h20v16H2z"), Of(Blue, "M3 5h18v4H3z"), Of(Paper, "M3 9h18v10H3z"), Of(Green, "M5 11l4 3-4 3v-2l1.500-1L5 13zM10 16h6v1.500h-6z"), Of(Red, "M18 6h2v2h-2z"));
    public static readonly VectorPath Programs = Picture(Of(Edge, "M2 2h15v13H2z"), Of(Paper, "M3 6h13v8H3z"), Of(Green, "M3 3h13v3H3z"), Of(Edge, "M7 9h15v13H7z"), Of(Paper, "M8 13h13v8H8z"), Of(Blue, "M8 10h13v3H8z"));
    public static readonly VectorPath Recent = Picture([.. Sheet, Of(Edge, "M16 12a6 6 0 1 0 0.100 0z"), Of(Paper, "M16 13.500a4.500 4.500 0 1 0 0.100 0z"), Of(Red, "M15.300 15h1.400v3.300H19v1.400h-3.700z")]);
    public static readonly VectorPath Favourites = Picture([.. Folders, Of(Red, "M15 9l2 4.500 5 0.500-3.800 3.200 1.200 4.800L15 19.500 10.600 22l1.200-4.800L8 14l5-0.500z")]);
    public static readonly VectorPath Key = Picture(Of(Amber, "M8 3a6 6 0 1 0 0.100 0zM12 8h11v3.500h-2V14h-3v-2.500h-1.500V14h-4z"), Of(Yellow, "M8 5a4 4 0 1 0 0.100 0z"), Of(Amber, "M7 7.500a1.500 1.500 0 1 0 0.100 0z"));
    public static readonly VectorPath Shut = Picture(Of(Dark, "M1 4h17v13H1z"), Of(Sky, "M2.500 5.500h14v10h-14z"), Of(Grey, "M5 19h9v2H5z"), Of(Red, "M17 11a6 6 0 1 0 0.100 0z"), Of(Paper, "M16.200 13h1.600v4h-1.600z"));

    // The two at the foot of the two-column menu: a coloured square each, lit from above.
    public static readonly VectorPath LogOff = Picture(Of(0x9A6208, "M3 1h18l2 2v18l-2 2H3l-2-2V3z"), Of(0xE9A21E, "M3 2.500h18l0.500 0.500v18l-0.500 0.500H3L2.500 21V3z"), Of(0xF7C35A, "M3 2.500h18.500V9H2.500V3z"), Of(Paper, "M5 5h8v3h-2V7H7v10h4v-1h2v3H5zM10 10.500h5V7.500l5 4.500-5 4.500v-3h-5z"));
    public static readonly VectorPath TurnOff = Picture(Of(0x8A1E10, "M3 1h18l2 2v18l-2 2H3l-2-2V3z"), Of(0xD23B2A, "M3 2.500h18l0.500 0.500v18l-0.500 0.500H3L2.500 21V3z"), Of(0xE8705C, "M3 2.500h18.500V9H2.500V3z"), Of(Paper, "M10.800 4.500h2.400v8h-2.400zM8 6.200v2.900a4.700 4.700 0 1 0 8 0V6.200a7.200 7.200 0 1 1-8 0z"));

    /// <summary>The picture of a menu's line, or null where the plain mark serves.</summary>
    public static VectorPath? For(MenuNode node) => node.Name switch
    {
        "Documents" => Documents,
        "Recent" => Recent,
        "Computer" => Computer,
        "Control Panel" => Panel,
        "Settings" => Settings,
        "Search" or "Find" => Search,
        "Run..." => Run,
        "Programs" => Programs,
        "Favourites" => Favourites,
        "Log Off..." => Key,
        "Shut Down..." => Shut,
        _ => node.Mark == Marks.Folder ? Folder : node.Mark == Marks.Document ? Document
            : node.Mark == Marks.Picture ? Photo : node.Mark == Marks.Note ? Music : null,
    };
}
