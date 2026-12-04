namespace Gwcd.Core.Localization;

public sealed partial class Texts
{
    public static readonly Texts English = new()
    {
        Language = UiLanguage.English,
        NativeName = "English",

        WindowTitle = "GWCD – water cooler screen",
        Subtitle = "Animations for your water cooler screen",
        SettingsButton = "⚙  Settings",
        NowOnScreen = "ON SCREEN NOW",
        NothingPlaying = "Nothing playing.\nPick a GIF on the right.",
        StopAnimation = "■  Stop animation",
        Library = "LIBRARY",
        LibraryHint = "Click to show on screen  •  Drag GIFs here  •  × removes",
        AddGif = "Add GIF",
        AddGifButton = "+  Add GIF",
        MenuShowOnScreen = "Show on screen",
        MenuRemove = "Remove from library",
        PickFilesTitle = "Choose GIFs or images for the screen",
        PickFilesFilter = "Animations and images|*.gif;*.png;*.jpg;*.jpeg;*.bmp|All files|*.*",
        NoSupportedFiles = "No supported files. Use GIF, PNG, JPG or BMP.",
        Converting = file => $"Converting {file}…",
        SomeFilesFailed = "Some files could not be added:",
        ConfirmRemove = name => $"Remove \"{name}\" from the library?",
        Removing = name => $"Removing {name}…",
        ApplyingSettings = (i, n, name) => $"Applying settings ({i}/{n}) {name}…",

        ImportTooManyFrames = (count, max) => $"The animation has {count} frames; the limit is {max}.",
        ImportUnsupported = formats => $"Unsupported format. Use: {formats}.",
        ImportCorrupt = "The file is not a valid image or is damaged.",
        ImportNotFound = "File not found.",
        ImportTooLarge = (w, h) => $"Image too large ({w}x{h}).",
        ImportFrameTooBig = "A frame is still too large even at maximum compression.",

        SettingsTitle = "Settings",
        SectionImage = "IMAGE ON SCREEN",
        SectionApp = "APP",
        Rotation = "Rotation",
        RotationNormal = "0° (normal)",
        RotationUpsideDown = "180° (upside down)",
        Fit = "Framing",
        FitFill = "Fill the screen (crops the edges)",
        FitWhole = "Show whole image (black bars)",
        Quality = "Image quality",
        QualityMax = "Maximum (sharpest, larger frames)",
        QualityHigh = "High (default)",
        QualityMedium = "Medium",
        QualityLow = "Economy (smaller frames)",
        QualityCustom = q => $"Custom ({q})",
        OnClose = "When closing the window",
        OnCloseKeepPlaying = "Keep playing (stays in the tray icon)",
        OnCloseStopAndExit = "Stop the screen and exit",
        Autostart = "Play automatically when the PC starts",
        LanguageLabel = "Language",
        LanguageSystem = "Automatic (Windows language)",
        Back = "←  Back",
        Save = "Save",

        HelpRotation =
            "Rotates the image before sending it to the screen. Use it when the water cooler is " +
            "mounted sideways or upside down and the animation looks tilted.\n\n" +
            "0° is the factory position. Changing it reconverts every GIF in the library.",
        HelpFit =
            "Fill the screen: the animation covers the whole screen and whatever goes past the edges " +
            "is cropped. Since the screen is round, this looks best for most GIFs.\n\n" +
            "Show whole image: the full animation is shown, with black bars where there is space " +
            "left. Use it when there is text or detail near the edges.\n\n" +
            "Changing it reconverts every GIF in the library.",
        HelpQuality =
            "Compression of each frame sent to the screen. Higher is sharper (less blur in gradients " +
            "and text), but each frame gets bigger and takes longer to reach the screen.\n\n" +
            "High (default) is a good balance. Changing it reconverts every GIF in the library.",
        HelpOnClose =
            "Keep playing: the X only closes this window. The animation stays on the screen and GWCD " +
            "lives in the tray icon, next to the clock, using little memory. Click the icon to come " +
            "back.\n\n" +
            "Stop the screen and exit: the X closes everything and the screen stops updating.",
        HelpAutostart =
            "When you sign in to Windows, GWCD starts in the background and plays the last animation " +
            "you chose, without opening this window.",
        HelpLanguage =
            "Language of the window, the tray icon and the messages.\n\n" +
            "Automatic follows the Windows language; if it is neither Portuguese nor Spanish, GWCD " +
            "shows up in English.",

        Starting = "Starting…",
        PlayerStopped = "Player stopped",
        PlayerExited = "Player closed",
        PlayerMissing = "GWCDPlayer.exe not found",
        UnknownState = "Unknown state",
        Playing = size => $"Playing on the {size} screen",
        NothingSelected = "No animation selected",
        AnimationDamaged = "The animation file is damaged. Remove the GIF and add it again.",
        AnimationOpenFailed = "Could not open the animation. Pick the GIF again in the library.",
        ScreenNotFound = "Screen not found. Check that its USB cable is plugged in.",
        ScreenUnexpectedReply = "The screen replied unexpectedly. Reconnecting…",
        ScreenConnectionLost = "Lost the connection to the screen. Reconnecting…",

        UsbTimeout = "The screen stopped responding. Unplug its USB cable and plug it back in to restart it.",
        UsbDisconnected = "The screen was disconnected. Waiting for it to come back…",
        UsbRejected = "The screen rejected the command. Trying again…",
        UsbAborted = "Communication with the screen was interrupted. Trying again…",
        UsbInUse = "The screen is being used by another program (close WebBrowserV22Port2020).",
        UsbInitFailed = "Windows could not start talking to the screen. Unplug its USB cable and plug it back in.",
        UsbOther = detail => $"USB communication with the screen failed: {detail}.",
        WithErrorCode = (text, code) => $"{text} (error {code})",

        TrayOpen = app => $"Open {app}",
        TrayStopAndExit = "Stop the screen and exit",
    };
}
