namespace Gwcd.Core.Localization;

public sealed partial class Texts
{
    public static readonly Texts Spanish = new()
    {
        Language = UiLanguage.Spanish,
        NativeName = "Español",

        WindowTitle = "GWCD – pantalla del water cooler",
        Subtitle = "Animaciones para la pantalla del water cooler",
        SettingsButton = "⚙  Configuración",
        NowOnScreen = "EN PANTALLA AHORA",
        NothingPlaying = "Nada en reproducción.\nElige un GIF a la derecha.",
        StopAnimation = "■  Detener animación",
        Library = "BIBLIOTECA",
        LibraryHint = "Haz clic para mostrar en pantalla  •  Arrastra GIFs aquí  •  × quita",
        AddGif = "Agregar GIF",
        AddGifButton = "+  Agregar GIF",
        MenuShowOnScreen = "Mostrar en pantalla",
        MenuRemove = "Quitar de la biblioteca",
        PickFilesTitle = "Elige GIFs o imágenes para la pantalla",
        PickFilesFilter = "Animaciones e imágenes|*.gif;*.png;*.jpg;*.jpeg;*.bmp|Todos los archivos|*.*",
        NoSupportedFiles = "Ningún archivo compatible. Usa GIF, PNG, JPG o BMP.",
        Converting = file => $"Convirtiendo {file}…",
        SomeFilesFailed = "Algunos archivos no se pudieron agregar:",
        ConfirmRemove = name => $"¿Quitar \"{name}\" de la biblioteca?",
        Removing = name => $"Quitando {name}…",
        ApplyingSettings = (i, n, name) => $"Aplicando configuración ({i}/{n}) {name}…",

        ImportTooManyFrames = (count, max) => $"La animación tiene {count} cuadros; el límite es {max}.",
        ImportUnsupported = formats => $"Formato no compatible. Usa: {formats}.",
        ImportCorrupt = "El archivo no es una imagen válida o está dañado.",
        ImportNotFound = "Archivo no encontrado.",
        ImportTooLarge = (w, h) => $"Imagen demasiado grande ({w}x{h}).",
        ImportFrameTooBig = "Un cuadro sigue siendo demasiado grande incluso con la compresión máxima.",

        SettingsTitle = "Configuración",
        SectionImage = "IMAGEN EN PANTALLA",
        SectionApp = "APLICACIÓN",
        Rotation = "Rotación",
        RotationNormal = "0° (normal)",
        RotationUpsideDown = "180° (al revés)",
        Fit = "Encuadre",
        FitFill = "Llenar la pantalla (recorta los bordes)",
        FitWhole = "Mostrar completa (bordes negros)",
        Quality = "Calidad de imagen",
        QualityMax = "Máxima (más nítida, cuadros más grandes)",
        QualityHigh = "Alta (predeterminada)",
        QualityMedium = "Media",
        QualityLow = "Económica (cuadros más pequeños)",
        QualityCustom = q => $"Personalizada ({q})",
        OnClose = "Al cerrar la ventana",
        OnCloseKeepPlaying = "Seguir reproduciendo (queda en la bandeja)",
        OnCloseStopAndExit = "Detener la pantalla y salir",
        Autostart = "Reproducir automáticamente al encender el PC",
        LanguageLabel = "Idioma",
        LanguageSystem = "Automático (idioma de Windows)",
        Back = "←  Volver",
        Save = "Guardar",

        HelpRotation =
            "Gira la imagen antes de enviarla a la pantalla. Úsalo cuando el water cooler está montado " +
            "de lado o al revés y la animación se ve torcida.\n\n" +
            "0° es la posición de fábrica. Cambiarlo vuelve a convertir todos los GIFs de la biblioteca.",
        HelpFit =
            "Llenar la pantalla: la animación ocupa toda la pantalla y lo que sobresale de los bordes " +
            "se recorta. Como la pantalla es redonda, es lo que mejor queda en la mayoría de los GIFs.\n\n" +
            "Mostrar completa: la animación se ve entera, con franjas negras donde sobra espacio. " +
            "Úsalo cuando haya texto o detalles cerca de los bordes.\n\n" +
            "Cambiarlo vuelve a convertir todos los GIFs de la biblioteca.",
        HelpQuality =
            "Compresión de cada cuadro enviado a la pantalla. Más alta se ve más nítida (menos " +
            "borrones en degradados y textos), pero cada cuadro ocupa más y tarda más en llegar a la " +
            "pantalla.\n\n" +
            "Alta (predeterminada) es un buen equilibrio. Cambiarla vuelve a convertir todos los GIFs " +
            "de la biblioteca.",
        HelpOnClose =
            "Seguir reproduciendo: la X cierra solo esta ventana. La animación sigue en la pantalla y " +
            "GWCD queda en el icono de la bandeja, junto al reloj, usando poca memoria. Haz clic en el " +
            "icono para volver.\n\n" +
            "Detener la pantalla y salir: la X cierra todo y la pantalla deja de actualizarse.",
        HelpAutostart =
            "Cuando inicias sesión en Windows, GWCD arranca en segundo plano y reproduce la última " +
            "animación elegida, sin abrir esta ventana.",
        HelpLanguage =
            "Idioma de la ventana, del icono de la bandeja y de los mensajes.\n\n" +
            "Automático sigue el idioma de Windows; si no es portugués ni español, GWCD aparece en " +
            "inglés.",

        Starting = "Iniciando…",
        PlayerStopped = "Reproductor detenido",
        PlayerExited = "Reproductor cerrado",
        PlayerMissing = "No se encontró GWCDPlayer.exe",
        UnknownState = "Estado desconocido",
        Playing = size => $"Reproduciendo en la pantalla {size}",
        NothingSelected = "Ninguna animación seleccionada",
        AnimationDamaged = "El archivo de la animación está dañado. Quita el GIF y agrégalo de nuevo.",
        AnimationOpenFailed = "No se pudo abrir la animación. Elige el GIF de nuevo en la biblioteca.",
        ScreenNotFound = "Pantalla no encontrada. Comprueba que su cable USB esté conectado.",
        ScreenUnexpectedReply = "La pantalla respondió de forma inesperada. Reconectando…",
        ScreenConnectionLost = "Se perdió la conexión con la pantalla. Reconectando…",

        UsbTimeout = "La pantalla dejó de responder. Desconecta y vuelve a conectar su cable USB para reiniciarla.",
        UsbDisconnected = "La pantalla se desconectó. Esperando a que vuelva…",
        UsbRejected = "La pantalla rechazó el comando. Intentando de nuevo…",
        UsbAborted = "Se interrumpió la comunicación con la pantalla. Intentando de nuevo…",
        UsbInUse = "La pantalla está en uso por otro programa (cierra WebBrowserV22Port2020).",
        UsbInitFailed = "Windows no pudo iniciar la comunicación con la pantalla. Desconecta y vuelve a conectar su cable USB.",
        UsbOther = detail => $"Falló la comunicación USB con la pantalla: {detail}.",
        WithErrorCode = (text, code) => $"{text} (error {code})",

        TrayOpen = app => $"Abrir {app}",
        TrayStopAndExit = "Detener la pantalla y salir",
    };
}
