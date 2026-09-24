using System.Collections.Generic;
using System.Linq;
using BookLibrary.Models;

namespace BookLibrary.ViewModels
{
    // Texto visible de cada estado de lectura, compartido por las tarjetas, el diálogo de
    // edición y los filtros para que siempre digan lo mismo.
    public static class ReadingStatusLabels
    {
        public static readonly IReadOnlyList<ReadingStatus> All =
            new[] { ReadingStatus.Pendiente, ReadingStatus.Leyendo, ReadingStatus.Leido };

        public static string ToText(ReadingStatus status) => status switch
        {
            ReadingStatus.Leyendo => "Leyendo",
            ReadingStatus.Leido => "Leído",
            _ => "Pendiente"
        };

        public static ReadingStatus FromText(string text) =>
            All.FirstOrDefault(s => ToText(s) == text);
    }
}
