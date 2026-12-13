using Avalonia.Media;

namespace PolhemMd.Theme;

/// <summary>
/// The icons the app draws, from Lucide (https://lucide.dev, ISC License; see THIRD-PARTY-NOTICES.md). Each is the path
/// data of the icon's SVG on its 24-unit grid, drawn by <see cref="IconGlyph"/> with Lucide's 2-unit round stroke.
/// </summary>
/// <remarks>Only the icons the app uses are here; add one by copying the path data of its SVG.</remarks>
internal static class AppIcons
{
    public static Geometry Plus { get; } = StreamGeometry.Parse("M5 12h14 M12 5v14");

    public static Geometry Minus { get; } = StreamGeometry.Parse("M5 12h14");

    public static Geometry PanelLeft { get; } = StreamGeometry.Parse("M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2z M9 3v18");

    public static Geometry PencilLine { get; } = StreamGeometry.Parse("M13 21h8 M15 5l4 4 M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z");

    public static Geometry BookOpen { get; } = StreamGeometry.Parse("M12 7v14 M3 18a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h5a4 4 0 0 1 4 4 4 4 0 0 1 4-4h5a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1h-6a3 3 0 0 0-3 3 3 3 0 0 0-3-3z");

    public static Geometry Download { get; } = StreamGeometry.Parse("M12 15V3 M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4 M7 10l5 5 5-5");

    public static Geometry FileUp { get; } = StreamGeometry.Parse("M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7z M14 2v4a2 2 0 0 0 2 2h4 M12 12v6 M15 15l-3-3-3 3");

    public static Geometry Save { get; } = StreamGeometry.Parse("M15.2 3a2 2 0 0 1 1.4.6l3.8 3.8a2 2 0 0 1 .6 1.4V19a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z M17 21v-7a1 1 0 0 0-1-1H8a1 1 0 0 0-1 1v7 M7 3v4a1 1 0 0 0 1 1h7");

    public static Geometry Columns2 { get; } = StreamGeometry.Parse("M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2z M12 3v18");

    public static Geometry Eye { get; } = StreamGeometry.Parse("M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0 M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0z");

    public static Geometry Sparkles { get; } = StreamGeometry.Parse("M11.017 2.814a1 1 0 0 1 1.966 0l1.051 5.558a2 2 0 0 0 1.594 1.594l5.558 1.051a1 1 0 0 1 0 1.966l-5.558 1.051a2 2 0 0 0-1.594 1.594l-1.051 5.558a1 1 0 0 1-1.966 0l-1.051-5.558a2 2 0 0 0-1.594-1.594l-5.558-1.051a1 1 0 0 1 0-1.966l5.558-1.051a2 2 0 0 0 1.594-1.594z M20 2v4 M22 4h-4 M2 20a2 2 0 1 0 4 0a2 2 0 1 0 -4 0z");

    public static Geometry Settings { get; } = StreamGeometry.Parse("M9.671 4.136a2.34 2.34 0 0 1 4.659 0 2.34 2.34 0 0 0 3.319 1.915 2.34 2.34 0 0 1 2.33 4.033 2.34 2.34 0 0 0 0 3.831 2.34 2.34 0 0 1-2.33 4.033 2.34 2.34 0 0 0-3.319 1.915 2.34 2.34 0 0 1-4.659 0 2.34 2.34 0 0 0-3.32-1.915 2.34 2.34 0 0 1-2.33-4.033 2.34 2.34 0 0 0 0-3.831A2.34 2.34 0 0 1 6.35 6.051a2.34 2.34 0 0 0 3.319-1.915 M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0z");

    public static Geometry Folder { get; } = StreamGeometry.Parse("M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z");

    public static Geometry FolderOpen { get; } = StreamGeometry.Parse("M6 14l1.5-2.9A2 2 0 0 1 9.24 10H20a2 2 0 0 1 1.94 2.5l-1.54 6a2 2 0 0 1-1.95 1.5H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H18a2 2 0 0 1 2 2v2");

    public static Geometry FileText { get; } = StreamGeometry.Parse("M6 22a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h8a2.4 2.4 0 0 1 1.704.706l3.588 3.588A2.4 2.4 0 0 1 20 8v12a2 2 0 0 1-2 2z M14 2v5a1 1 0 0 0 1 1h5 M10 9H8 M16 13H8 M16 17H8");

    /// <summary>Lucide "text-select": the selection, as what goes with a chat message.</summary>
    public static Geometry TextSelect { get; } = StreamGeometry.Parse("M14 21h1 M14 3h1 M19 3a2 2 0 0 1 2 2 M21 14v1 M21 19a2 2 0 0 1-2 2 M21 9v1 M3 14v1 M3 9v1 M5 21a2 2 0 0 1-2-2 M5 3a2 2 0 0 0-2 2 M7 12h10 M7 16h6 M7 8h8 M9 21h1 M9 3h1");

    /// <summary>Lucide "file-x": no document, as what goes with a chat message.</summary>
    public static Geometry FileX { get; } = StreamGeometry.Parse("M6 22a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h8a2.4 2.4 0 0 1 1.704.706l3.588 3.588A2.4 2.4 0 0 1 20 8v12a2 2 0 0 1-2 2z M14 2v5a1 1 0 0 0 1 1h5 M14.5 12.5l-5 5 M9.5 12.5l5 5");

    public static Geometry FilePlus { get; } = StreamGeometry.Parse("M6 22a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h8a2.4 2.4 0 0 1 1.704.706l3.588 3.588A2.4 2.4 0 0 1 20 8v12a2 2 0 0 1-2 2z M14 2v5a1 1 0 0 0 1 1h5 M9 15h6 M12 18v-6");

    public static Geometry Import { get; } = StreamGeometry.Parse("M12 3v12 M8 11l4 4 4-4 M8 5H4a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-4");

    public static Geometry RefreshCw { get; } = StreamGeometry.Parse("M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8 M21 3v5h-5 M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16 M8 16H3v5");

    public static Geometry ChevronsDownUp { get; } = StreamGeometry.Parse("M7 20l5-5 5 5 M7 4l5 5 5-5");

    public static Geometry Check { get; } = StreamGeometry.Parse("M20 6 9 17l-5-5");

    public static Geometry Ellipsis { get; } = StreamGeometry.Parse("M11 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0z M18 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0z M4 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0z");

    public static Geometry X { get; } = StreamGeometry.Parse("M18 6 6 18 M6 6l12 12");

    public static Geometry CheckCheck { get; } = StreamGeometry.Parse("M18 6 7 17l-5-5 M22 10l-7.5 7.5L13 16");

    public static Geometry ChevronUp { get; } = StreamGeometry.Parse("M18 15l-6-6-6 6");

    public static Geometry ChevronDown { get; } = StreamGeometry.Parse("M6 9l6 6 6-6");

    public static Geometry ArrowLeft { get; } = StreamGeometry.Parse("M12 19l-7-7 7-7 M19 12H5");

    public static Geometry ArrowRight { get; } = StreamGeometry.Parse("M5 12h14 M12 5l7 7-7 7");

    public static Geometry RotateCcw { get; } = StreamGeometry.Parse("M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8 M3 3v5h5");

    public static Geometry Square { get; } = StreamGeometry.Parse("M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2z");

    public static Geometry SquarePen { get; } = StreamGeometry.Parse("M12 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7 M18.375 2.625a1 1 0 0 1 3 3l-9.013 9.014a2 2 0 0 1-.853.505l-2.873.84a.5.5 0 0 1-.62-.62l.84-2.873a2 2 0 0 1 .506-.852z");

    public static Geometry Paperclip { get; } = StreamGeometry.Parse("M16 6l-8.414 8.586a2 2 0 0 0 2.829 2.829l8.414-8.586a4 4 0 1 0-5.657-5.657l-8.379 8.551a6 6 0 1 0 8.485 8.485l8.379-8.551");

    public static Geometry PanelRightClose { get; } = StreamGeometry.Parse("M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2z M15 3v18 M8 9l3 3-3 3");

    public static Geometry Bot { get; } = StreamGeometry.Parse("M12 8V4H8 M6 8h12a2 2 0 0 1 2 2v8a2 2 0 0 1 -2 2h-12a2 2 0 0 1 -2 -2v-8a2 2 0 0 1 2 -2z M2 14h2 M20 14h2 M15 13v2 M9 13v2");

    public static Geometry Image { get; } = StreamGeometry.Parse("M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2z M7 9a2 2 0 1 0 4 0a2 2 0 1 0 -4 0z M21 15l-3.086-3.086a2 2 0 0 0-2.828 0L6 21");


    public static Geometry Command { get; } = StreamGeometry.Parse("M15 6v12a3 3 0 1 0 3-3H6a3 3 0 1 0 3 3V6a3 3 0 1 0-3 3h12a3 3 0 1 0-3-3");

    public static Geometry GitHub { get; } = StreamGeometry.Parse("M15 22v-4a4.8 4.8 0 0 0-1-3.5c3 0 6-2 6-5.5.08-1.25-.27-2.48-1-3.5.28-1.15.28-2.35 0-3.5 0 0-1 0-3 1.5-2.64-.5-5.36-.5-8 0C6 2 5 2 5 2c-.3 1.15-.3 2.35 0 3.5A5.403 5.403 0 0 0 4 9c0 3.5 3 5.5 6 5.5-.39.49-.68 1.05-.85 1.65-.17.6-.22 1.23-.15 1.85v4 M9 18c-4.51 2-5-2-7-2");

    /// <summary>Lucide "plug": the services the app connects to, such as GitHub.</summary>
    public static Geometry Plug { get; } = StreamGeometry.Parse("M12 22v-5 M9 8V2 M15 8V2 M18 8v5a4 4 0 0 1-4 4h-4a4 4 0 0 1-4-4V8Z");

    /// <summary>Lucide "git-branch": a branch of a repository.</summary>
    public static Geometry GitBranch { get; } = StreamGeometry.Parse("M6 3v12 M21 6a3 3 0 1 1-6 0a3 3 0 1 1 6 0 M9 18a3 3 0 1 1-6 0a3 3 0 1 1 6 0 M18 9a9 9 0 0 1-9 9");

    /// <summary>Lucide "circle-check": something that is set up.</summary>
    public static Geometry CircleCheck { get; } = StreamGeometry.Parse("M22 12a10 10 0 1 1-20 0a10 10 0 1 1 20 0 M9 12l2 2l4-4");

    /// <summary>Lucide "globe": a document opened from a web address.</summary>
    public static Geometry Cloud { get; } = StreamGeometry.Parse("M17.5 19H9a7 7 0 1 1 6.71-9h1.79a4.5 4.5 0 1 1 0 9Z");

    public static Geometry Globe { get; } = StreamGeometry.Parse("M22 12a10 10 0 1 1-20 0a10 10 0 1 1 20 0 M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20 M2 12h20");

    /// <summary>Lucide "search": finding text in the open folder.</summary>
    public static Geometry Search { get; } = StreamGeometry.Parse("M3 11a8 8 0 1 0 16 0a8 8 0 1 0 -16 0z M21 21l-4.34-4.34");

    /// <summary>Lucide "case-sensitive": whether a search matches case.</summary>
    public static Geometry CaseSensitive { get; } = StreamGeometry.Parse("M3 15l4-8 4 8 M4 13h6 M15 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0z M21 9v6");
}
