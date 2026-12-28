using System.Collections.Generic;
using System.Globalization;

namespace CuerdaWin
{
    /// <summary>
    /// Los textos se escriben en castellano en el código y aquí está su versión en catalán.
    /// Las pruebas avisan si falta alguno.
    /// </summary>
    internal static class Texts
    {
        public const string Spanish = "es";
        public const string Catalan = "ca";

        public static string Language { get; private set; } = Spanish;

        /// <param name="chosen">Idioma elegido en el menú, o null para seguir el de Windows.</param>
        public static void Use(string chosen)
        {
            string language = chosen ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Language = language == Catalan ? Catalan : Spanish;
        }

        /// <summary>Traduce el nombre de idioma que usa el instalador. Null si no es ninguno de los de Cuerda.</summary>
        public static string FromInstaller(string name)
        {
            return name.Trim() == "catalan" ? Catalan : name.Trim() == "spanish" ? Spanish : null;
        }

        public static string T(string text)
        {
            return Language == Catalan && InCatalan.TryGetValue(text, out string translated) ? translated : text;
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
            ["Fijada"] = "Fixada",
            ["Ya no está fijada"] = "Ja no està fixada",
            ["Deshecho"] = "Desfet",
            ["Guardado"] = "Desat",
            ["Descolgado  ·  Ctrl + Z lo devuelve"] = "Despenjat  ·  Ctrl + Z ho desfà",
            ["{0} prendas descolgadas  ·  Ctrl + Z lo devuelve"] = "{0} peces despenjades  ·  Ctrl + Z ho desfà",
            ["Descolgado, y el original en su carpeta  ·  Ctrl + Z lo devuelve"] =
                "Despenjat, i l’original a la seva carpeta  ·  Ctrl + Z ho desfà",
            ["El original no ha podido volver a su carpeta. Está en Documentos\\Cuerda."] =
                "L’original no ha pogut tornar a la seva carpeta. És a Documents\\Cuerda.",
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
            ["Hay una versión nueva de Cuerda"] = "Hi ha una versió nova de Cuerda",
            ["Tienes la {0} y ya está la {1}."] = "Tens la {0} i ja hi ha la {1}.",
            ["Más tarde"] = "Més tard",
            ["Actualizar"] = "Actualitza",
            ["Descargando Cuerda {0}"] = "S’està baixant Cuerda {0}",
            ["Se instalará sola y volverá a abrirse. Lo fijado se conserva."] = "S’instal·larà sola i es tornarà a obrir. El que tens fixat es conserva.",
            ["Instalando Cuerda {0}"] = "S’està instal·lant Cuerda {0}",
            ["No se ha podido actualizar"] = "No s’ha pogut actualitzar",
            ["Tu versión sigue funcionando. Puedes volver a intentarlo."] = "La teva versió continua funcionant. Pots tornar-ho a provar.",
            ["Ya tienes la última versión"] = "Ja tens l’última versió",
            ["Cuerda {0}"] = "Cuerda {0}",
            ["No se ha podido comprobar"] = "No s’ha pogut comprovar",
            ["Revisa la conexión y vuelve a intentarlo."] = "Revisa la connexió i torna-ho a provar.",

            // Icono junto al reloj
            ["Mostrar u ocultar la cuerda"] = "Mostra o amaga la corda",
            ["Buscar"] = "Cerca",
            ["Colgar imágenes y capturas"] = "Penja imatges i captures",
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
            [" y "] = " i ",
            ["Otra aplicación ya usa {0}. Puedes abrir la cuerda desde este icono."] =
                "Una altra aplicació ja fa servir {0}. Pots obrir la corda des d’aquesta icona."
        };
    }
}
