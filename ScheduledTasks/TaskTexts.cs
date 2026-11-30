using MediaBrowser.Controller.Configuration;

namespace Jellyfin.Plugin.ImageRepair.ScheduledTasks;

/// <summary>
/// Translated names / descriptions of the scheduled tasks, based on the server's UI language
/// (Dashboard -> General -> Preferred display language).
/// </summary>
internal static class TaskTexts
{
    // lang -> (repairName, repairDesc, restoreName, restoreDesc)
    private static readonly Dictionary<string, (string RepairName, string RepairDesc, string RestoreName, string RestoreDesc)> Texts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = ("Repair cast & crew images",
            "Finds actors and crew members with missing or broken images and re-downloads them.",
            "Restore missing cast & images",
            "Re-downloads the cast of movies and series that have none, then repairs all cast & crew images."),
        ["de"] = ("Bilder von Besetzung & Mitwirkenden reparieren",
            "Findet Schauspieler und Mitwirkende mit fehlenden oder defekten Bildern und lädt sie neu herunter.",
            "Fehlende Besetzung & Bilder wiederherstellen",
            "Lädt die Besetzung von Filmen und Serien ohne Besetzung neu und repariert danach alle Bilder von Besetzung & Mitwirkenden."),
        ["fr"] = ("Réparer les images de la distribution",
            "Trouve les acteurs et membres de l'équipe dont les images sont manquantes ou endommagées et les télécharge à nouveau.",
            "Restaurer la distribution et les images manquantes",
            "Télécharge à nouveau la distribution des films et séries qui n'en ont pas, puis répare toutes les images de la distribution."),
        ["es"] = ("Reparar imágenes del reparto",
            "Busca actores y miembros del equipo con imágenes faltantes o dañadas y las vuelve a descargar.",
            "Restaurar reparto e imágenes faltantes",
            "Vuelve a descargar el reparto de películas y series que no lo tienen y luego repara todas las imágenes del reparto."),
        ["it"] = ("Ripara immagini del cast",
            "Trova attori e membri della troupe con immagini mancanti o danneggiate e le scarica di nuovo.",
            "Ripristina cast e immagini mancanti",
            "Scarica di nuovo il cast di film e serie che non ne hanno, poi ripara tutte le immagini del cast."),
        ["nl"] = ("Afbeeldingen van cast & crew herstellen",
            "Zoekt acteurs en crewleden met ontbrekende of beschadigde afbeeldingen en downloadt ze opnieuw.",
            "Ontbrekende cast & afbeeldingen herstellen",
            "Downloadt de cast van films en series zonder cast opnieuw en herstelt daarna alle afbeeldingen van cast & crew."),
        ["pl"] = ("Napraw zdjęcia obsady",
            "Wyszukuje aktorów i członków ekipy z brakującymi lub uszkodzonymi zdjęciami i pobiera je ponownie.",
            "Przywróć brakującą obsadę i zdjęcia",
            "Ponownie pobiera obsadę filmów i seriali, które jej nie mają, a następnie naprawia wszystkie zdjęcia obsady."),
        ["pt"] = ("Reparar imagens do elenco",
            "Encontra atores e membros da equipa com imagens em falta ou danificadas e transfere-as novamente.",
            "Restaurar elenco e imagens em falta",
            "Transfere novamente o elenco de filmes e séries que não o têm e depois repara todas as imagens do elenco.")
    };

    public static (string RepairName, string RepairDesc, string RestoreName, string RestoreDesc) For(IServerConfigurationManager config)
    {
        var culture = config.Configuration.UICulture ?? "en";
        var lang = culture.Split('-', '_')[0];
        return Texts.TryGetValue(lang, out var t) ? t : Texts["en"];
    }
}
