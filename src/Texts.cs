using System.Collections.Generic;
using System.Globalization;

namespace CordaWin
{
    /// <summary>
    /// Los textos se escriben en castellano en el código y aquí están su versión en catalán y en inglés.
    /// Las pruebas avisan si falta alguno.
    /// </summary>
    internal static class Texts
    {
        public const string Spanish = "es";
        public const string Catalan = "ca";
        public const string English = "en";

        public static string Language { get; private set; } = Spanish;

        /// <param name="chosen">Idioma elegido en el menú, o null para seguir el de Windows; si no es ninguno de estos, inglés.</param>
        public static void Use(string chosen)
        {
            string language = chosen ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Language = language == Catalan || language == Spanish ? language : English;
        }

        /// <summary>Traduce el nombre de idioma que usa el instalador. Null si no es ninguno de los de Corda.</summary>
        public static string FromInstaller(string name)
        {
            return name.Trim() switch { "catalan" => Catalan, "spanish" => Spanish, "english" => English, _ => null };
        }

        public static string T(string text)
        {
            Dictionary<string, string> language = Language == Catalan ? InCatalan : Language == English ? InEnglish : null;
            return language != null && language.TryGetValue(text, out string translated) ? translated : text;
        }

        public static string T(string text, params object[] values) => string.Format(T(text), values);

        internal static readonly Dictionary<string, string> InCatalan = new Dictionary<string, string>
        {
            // Prendas
            ["Acceso directo"] = "Accés directe",
            ["Archivo"] = "Fitxer",
            ["Carpeta"] = "Carpeta",
            ["{0} elementos"] = "{0} elements",
            ["{0} y {1} más"] = "{0} i {1} més",
            ["No está en su sitio"] = "No és al seu lloc",

            // Avisos en la cuerda
            ["Aún no hay nada tendido. Haz una captura con Win + Mayús + S, copia algo o arrastra un archivo."] =
                "Encara no hi ha res estès. Fes una captura amb Win + Maj + S, copia alguna cosa o arrossega un fitxer.",
            ["Suéltalo para colgarlo"] = "Deixa’l anar per penjar-lo",
            ["✓  Copiado"] = "✓  Copiat",
            ["Fijada: no se descuelga al vaciar la cuerda"] = "Fixada: no es despenja en buidar la corda",
            ["Ya no está fijada"] = "Ja no està fixada",
            ["Deshecho"] = "Desfet",
            ["Guardado"] = "Desat",
            ["Descolgado  ·  Ctrl + Z lo devuelve"] = "Despenjat  ·  Ctrl + Z ho desfà",
            ["{0} prendas descolgadas  ·  Ctrl + Z lo devuelve"] = "{0} peces despenjades  ·  Ctrl + Z ho desfà",
            ["Descolgado, y el original en su carpeta  ·  Ctrl + Z lo devuelve"] =
                "Despenjat, i l’original a la seva carpeta  ·  Ctrl + Z ho desfà",
            ["El original no ha podido volver a su carpeta. Está en Documentos\\Corda."] =
                "L’original no ha pogut tornar a la seva carpeta. És a Documents\\Corda.",
            ["No se ha podido leer lo que has soltado."] = "No s’ha pogut llegir el que has deixat anar.",
            ["No se ha podido mover. No se ha borrado nada."] = "No s’ha pogut moure. No s’ha esborrat res.",
            ["No se ha podido copiar."] = "No s’ha pogut copiar.",
            ["No se ha podido guardar."] = "No s’ha pogut desar.",
            ["No se ha podido abrir la carpeta."] = "No s’ha pogut obrir la carpeta.",
            ["El archivo ya no está en su sitio."] = "El fitxer ja no és al seu lloc.",
            ["El archivo ya no está. La imagen aún se puede copiar o guardar."] =
                "El fitxer ja no hi és. La imatge encara es pot copiar o desar.",
            ["No hay ningún programa para abrirlo."] = "No hi ha cap programa per obrir-lo.",
            ["Otro programa está usando el portapapeles. Prueba otra vez."] =
                "Un altre programa està fent servir el porta-retalls. Torna-ho a provar.",

            // Menú de una prenda
            ["Copiar"] = "Copia",
            ["Copiar el texto de la imagen"] = "Copia el text de la imatge",
            ["Editar"] = "Edita",
            ["Abrir"] = "Obre",
            ["Mostrar en su carpeta"] = "Mostra a la seva carpeta",
            ["Guardar como…"] = "Anomena i desa…",
            ["Fijar"] = "Fixa",
            ["Dejar de fijar"] = "Deixa de fixar",
            ["Dejar flotando en pantalla"] = "Deixa flotant a la pantalla",
            ["Descolgar"] = "Despenja",
            ["Descolgar y devolver a su carpeta"] = "Despenja i torna a la seva carpeta",
            ["Imagen"] = "Imatge",
            ["Texto"] = "Text",

            // Ventanas
            ["Busca en notas, enlaces y en el texto de las capturas"] = "Cerca en notes, enllaços i en el text de les captures",
            ["Editar nota"] = "Edita la nota",
            ["Cancelar"] = "Cancel·la",
            ["Guardar"] = "Desa",
            ["¿Cómo lo cuelgo?"] = "Com el penjo?",
            ["No colgarlo"] = "No el pengis",
            ["El original se queda en su sitio"] = "L’original es queda al seu lloc",
            ["Mover el original"] = "Moure l’original",
            ["Al descolgarlo vuelve a su carpeta"] = "En despenjar-lo torna a la seva carpeta",
            ["Una copia"] = "Una còpia",
            ["El original no se toca"] = "L’original no es toca",

            // Actualizaciones
            ["Hay una versión nueva de Corda"] = "Hi ha una versió nova de Corda",
            ["Tienes la {0} y ya está la {1}."] = "Tens la {0} i ja hi ha la {1}.",
            ["Más tarde"] = "Més tard",
            ["Actualizar"] = "Actualitza",
            ["Descargando Corda {0}"] = "S’està baixant Corda {0}",
            ["Se instalará sola y volverá a abrirse. Todo lo colgado se conserva."] = "S’instal·larà sola i es tornarà a obrir. Tot el que tens penjat es conserva.",
            ["Instalando Corda {0}"] = "S’està instal·lant Corda {0}",
            ["No se ha podido actualizar"] = "No s’ha pogut actualitzar",
            ["Tu versión sigue funcionando. Puedes volver a intentarlo."] = "La teva versió continua funcionant. Pots tornar-ho a provar.",
            ["Ya tienes la última versión"] = "Ja tens l’última versió",
            ["Corda {0}"] = "Corda {0}",
            ["No se ha podido comprobar"] = "No s’ha pogut comprovar",
            ["Revisa la conexión y vuelve a intentarlo."] = "Revisa la connexió i torna-ho a provar.",

            // Icono junto al reloj
            ["Mostrar u ocultar la cuerda"] = "Mostra o amaga la corda",
            ["Buscar"] = "Cerca",
            ["Colgar imágenes y capturas"] = "Penja imatges i captures",
            ["Guardar las capturas solo en la cuerda"] = "Desa les captures només a la corda",
            ["Colgar textos"] = "Penja textos",
            ["Colgar enlaces"] = "Penja enllaços",
            ["Colgar archivos copiados"] = "Penja fitxers copiats",
            ["Arrancar con Windows"] = "Arrenca amb el Windows",
            ["Idioma"] = "Idioma",
            ["El de Windows"] = "El del Windows",
            ["Buscar actualizaciones"] = "Cerca actualitzacions",
            ["Avisar de las versiones nuevas"] = "Avisa de les versions noves",
            ["Descolgar todo lo que no esté fijado"] = "Despenja tot el que no estigui fixat",
            ["Salir"] = "Surt",
            ["Windows no ha dejado cambiar el arranque."] = "El Windows no ha deixat canviar l’arrencada.",

            // Bordes del panel táctil
            ["Bordes del panel táctil"] = "Vores del tauler tàctil",
            ["Bordes del panel táctil: no hay uno compatible"] = "Vores del tauler tàctil: no n’hi ha cap de compatible",
            ["Activar"] = "Activa",
            ["Borde izquierdo"] = "Vora esquerra",
            ["Borde derecho"] = "Vora dreta",
            ["Borde de arriba"] = "Vora de dalt",
            ["Borde de abajo"] = "Vora de baix",
            ["Doble toque"] = "Doble toc",
            ["Esquina de arriba a la izquierda"] = "Cantonada de dalt a l’esquerra",
            ["Esquina de arriba a la derecha"] = "Cantonada de dalt a la dreta",
            ["Esquina de abajo a la izquierda"] = "Cantonada de baix a l’esquerra",
            ["Esquina de abajo a la derecha"] = "Cantonada de baix a la dreta",
            ["Anchura del borde"] = "Amplada de la vora",
            ["Estrecha"] = "Estreta",
            ["Normal"] = "Normal",
            ["Ancha"] = "Ampla",
            ["Zona de los lados"] = "Zona dels costats",
            ["De esquina a esquina"] = "De cantonada a cantonada",
            ["Tres cuartos, desde abajo"] = "Tres quarts, des de baix",
            ["La mitad de abajo"] = "La meitat de baix",
            ["Ajuste fino siempre (si no, con Ctrl)"] = "Ajust fi sempre (si no, amb Ctrl)",
            ["Solo con Mayús pulsada"] = "Només amb Maj premuda",
            ["Dejar quieto el puntero"] = "Deixa quiet el punter",
            ["Nada"] = "Res",
            ["Volumen"] = "Volum",
            ["Luz de la pantalla"] = "Llum de la pantalla",
            ["Cambiar de canción"] = "Canvia de cançó",
            ["Bajar y subir la cuerda"] = "Baixa i puja la corda",
            ["Silenciar"] = "Silencia",
            ["Reproducir o pausar"] = "Reprodueix o pausa",
            ["Canción siguiente"] = "Cançó següent",
            ["Canción anterior"] = "Cançó anterior",
            ["Buscar en la cuerda"] = "Cerca a la corda",
            ["Vista de tareas"] = "Visualització de tasques",
            ["Salvapantallas"] = "Estalvi de pantalla",
            ["Apagar la pantalla"] = "Apaga la pantalla",
            ["Bloquear el equipo"] = "Bloca l’equip",
            ["Siguiente"] = "Següent",
            ["Anterior"] = "Anterior",
            ["Silencio"] = "Silenci",
            ["Esta pantalla no se deja regular"] = "Aquesta pantalla no es pot regular",
            ["Esta salida no deja cambiar el volumen"] = "Aquesta sortida no deixa canviar el volum",

            [" y "] = " i ",
            ["Otra aplicación ya usa {0}. Puedes abrir la cuerda desde este icono."] =
                "Una altra aplicació ja fa servir {0}. Pots obrir la corda des d’aquesta icona."
        };

        internal static readonly Dictionary<string, string> InEnglish = new Dictionary<string, string>
        {
            ["Acceso directo"] = "Shortcut",
            ["Archivo"] = "File",
            ["Carpeta"] = "Folder",
            ["{0} elementos"] = "{0} items",
            ["{0} y {1} más"] = "{0} and {1} more",
            ["No está en su sitio"] = "Not where it was",
            ["Aún no hay nada tendido. Haz una captura con Win + Mayús + S, copia algo o arrastra un archivo."] = "Nothing hanging yet. Take a screenshot with Win + Shift + S, copy something or drag a file here.",
            ["Suéltalo para colgarlo"] = "Drop it to hang it",
            ["✓  Copiado"] = "✓  Copied",
            ["Fijada: no se descuelga al vaciar la cuerda"] = "Pinned: it stays when you clear the line",
            ["Ya no está fijada"] = "No longer pinned",
            ["Deshecho"] = "Undone",
            ["Guardado"] = "Saved",
            ["Descolgado  ·  Ctrl + Z lo devuelve"] = "Taken down  ·  Ctrl + Z brings it back",
            ["{0} prendas descolgadas  ·  Ctrl + Z lo devuelve"] = "{0} items taken down  ·  Ctrl + Z brings them back",
            ["Descolgado, y el original en su carpeta  ·  Ctrl + Z lo devuelve"] = "Taken down, and the original is back in its folder  ·  Ctrl + Z undoes it",
            ["El original no ha podido volver a su carpeta. Está en Documentos\\Corda."] = "The original couldn’t go back to its folder. It is in Documents\\Corda.",
            ["No se ha podido leer lo que has soltado."] = "Couldn’t read what you dropped.",
            ["No se ha podido mover. No se ha borrado nada."] = "Couldn’t move it. Nothing was deleted.",
            ["No se ha podido copiar."] = "Couldn’t copy it.",
            ["No se ha podido guardar."] = "Couldn’t save it.",
            ["No se ha podido abrir la carpeta."] = "Couldn’t open the folder.",
            ["El archivo ya no está en su sitio."] = "The file is no longer where it was.",
            ["El archivo ya no está. La imagen aún se puede copiar o guardar."] = "The file is gone. You can still copy or save the picture.",
            ["No hay ningún programa para abrirlo."] = "No program can open it.",
            ["Otro programa está usando el portapapeles. Prueba otra vez."] = "Another program is using the clipboard. Try again.",
            ["Copiar"] = "Copy",
            ["Copiar el texto de la imagen"] = "Copy text from the picture",
            ["Editar"] = "Edit",
            ["Abrir"] = "Open",
            ["Mostrar en su carpeta"] = "Show in folder",
            ["Guardar como…"] = "Save as…",
            ["Fijar"] = "Pin",
            ["Dejar de fijar"] = "Unpin",
            ["Dejar flotando en pantalla"] = "Float on screen",
            ["Descolgar"] = "Take down",
            ["Descolgar y devolver a su carpeta"] = "Take down and return to its folder",
            ["Imagen"] = "Picture",
            ["Texto"] = "Text",
            ["Busca en notas, enlaces y en el texto de las capturas"] = "Search notes, links and the text in screenshots",
            ["Editar nota"] = "Edit note",
            ["Cancelar"] = "Cancel",
            ["Guardar"] = "Save",
            ["¿Cómo lo cuelgo?"] = "How should I hang it?",
            ["No colgarlo"] = "Don’t hang it",
            ["El original se queda en su sitio"] = "The original stays where it is",
            ["Mover el original"] = "Move the original",
            ["Al descolgarlo vuelve a su carpeta"] = "It returns to its folder when taken down",
            ["Una copia"] = "A copy",
            ["El original no se toca"] = "The original isn’t touched",
            ["Hay una versión nueva de Corda"] = "A new version of Corda is available",
            ["Tienes la {0} y ya está la {1}."] = "You have {0}, and {1} is out.",
            ["Más tarde"] = "Later",
            ["Actualizar"] = "Update",
            ["Descargando Corda {0}"] = "Downloading Corda {0}",
            ["Se instalará sola y volverá a abrirse. Todo lo colgado se conserva."] = "It will install itself and reopen. Everything hanging is kept.",
            ["Instalando Corda {0}"] = "Installing Corda {0}",
            ["No se ha podido actualizar"] = "Couldn’t update",
            ["Tu versión sigue funcionando. Puedes volver a intentarlo."] = "Your version still works. You can try again.",
            ["Ya tienes la última versión"] = "You have the latest version",
            ["Corda {0}"] = "Corda {0}",
            ["No se ha podido comprobar"] = "Couldn’t check",
            ["Revisa la conexión y vuelve a intentarlo."] = "Check your connection and try again.",
            ["Mostrar u ocultar la cuerda"] = "Show or hide the line",
            ["Buscar"] = "Search",
            ["Colgar imágenes y capturas"] = "Hang pictures and screenshots",
            ["Guardar las capturas solo en la cuerda"] = "Keep screenshots only on the line",
            ["Colgar textos"] = "Hang text",
            ["Colgar enlaces"] = "Hang links",
            ["Colgar archivos copiados"] = "Hang copied files",
            ["Arrancar con Windows"] = "Start with Windows",
            ["Idioma"] = "Language",
            ["El de Windows"] = "Same as Windows",
            ["Buscar actualizaciones"] = "Check for updates",
            ["Avisar de las versiones nuevas"] = "Notify me about new versions",
            ["Descolgar todo lo que no esté fijado"] = "Take down everything that isn’t pinned",
            ["Salir"] = "Quit",
            ["Windows no ha dejado cambiar el arranque."] = "Windows didn’t allow changing the startup setting.",
            ["Bordes del panel táctil"] = "Touchpad edges",
            ["Bordes del panel táctil: no hay uno compatible"] = "Touchpad edges: no compatible touchpad",
            ["Activar"] = "Turn on",
            ["Borde izquierdo"] = "Left edge",
            ["Borde derecho"] = "Right edge",
            ["Borde de arriba"] = "Top edge",
            ["Borde de abajo"] = "Bottom edge",
            ["Doble toque"] = "Double tap",
            ["Esquina de arriba a la izquierda"] = "Top left corner",
            ["Esquina de arriba a la derecha"] = "Top right corner",
            ["Esquina de abajo a la izquierda"] = "Bottom left corner",
            ["Esquina de abajo a la derecha"] = "Bottom right corner",
            ["Anchura del borde"] = "Edge width",
            ["Estrecha"] = "Narrow",
            ["Normal"] = "Normal",
            ["Ancha"] = "Wide",
            ["Zona de los lados"] = "Side area",
            ["De esquina a esquina"] = "Corner to corner",
            ["Tres cuartos, desde abajo"] = "Three quarters, from the bottom",
            ["La mitad de abajo"] = "Bottom half",
            ["Ajuste fino siempre (si no, con Ctrl)"] = "Always fine control (otherwise hold Ctrl)",
            ["Solo con Mayús pulsada"] = "Only while holding Shift",
            ["Dejar quieto el puntero"] = "Hold the pointer still",
            ["Nada"] = "Nothing",
            ["Volumen"] = "Volume",
            ["Luz de la pantalla"] = "Screen brightness",
            ["Cambiar de canción"] = "Skip track",
            ["Bajar y subir la cuerda"] = "Pull the line down and up",
            ["Silenciar"] = "Mute",
            ["Reproducir o pausar"] = "Play or pause",
            ["Canción siguiente"] = "Next track",
            ["Canción anterior"] = "Previous track",
            ["Buscar en la cuerda"] = "Search the line",
            ["Vista de tareas"] = "Task view",
            ["Salvapantallas"] = "Screen saver",
            ["Apagar la pantalla"] = "Turn off the display",
            ["Bloquear el equipo"] = "Lock the computer",
            ["Siguiente"] = "Next",
            ["Anterior"] = "Previous",
            ["Silencio"] = "Muted",
            ["Esta pantalla no se deja regular"] = "This display can’t be adjusted",
            ["Esta salida no deja cambiar el volumen"] = "This output’s volume can’t be changed",
            [" y "] = " and ",
            ["Otra aplicación ya usa {0}. Puedes abrir la cuerda desde este icono."] = "Another app already uses {0}. You can open the line from this icon.",
        };
    }
}
