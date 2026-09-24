using System;

namespace BookLibrary.Models
{
    public class Book
    {
        public int Id { get; set; }

        public string? ISBN { get; set; }

        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public int? Year { get; set; }
        public string CoverUrl { get; set; } = string.Empty;
        public byte[]? CoverData { get; set; }
        public string Notes { get; set; } = string.Empty;
        public DateTime AddedDate { get; set; } = DateTime.Now;

        public ReadingStatus ReadingStatus { get; set; } = ReadingStatus.Pendiente;
        public DateTime? FinishedDate { get; set; }

        // 0 = sin puntuar, 1..5 estrellas
        public int Rating { get; set; }

        // Etiquetas libres del usuario, separadas por comas (ver MainViewModel.SplitTags)
        public string Tags { get; set; } = string.Empty;

        // Borrado suave: con valor, el libro está en la papelera (ver BookRepository)
        public DateTime? DeletedDate { get; set; }

        // Lista de deseos: libros que quieres pero todavía no tienes
        public bool IsWishlist { get; set; }

        // Préstamo: a quién se lo has dejado y desde cuándo (vacío = está en casa)
        public string LoanedTo { get; set; } = string.Empty;
        public DateTime? LoanedDate { get; set; }

        // Géneros separados por comas, igual que las etiquetas (ver MainViewModel.SplitTags)
        public string Genre { get; set; } = string.Empty;
        public int? Pages { get; set; }
        public string Language { get; set; } = string.Empty;

        // Dónde está en casa (p. ej. "Salón, estantería 2")
        public string Location { get; set; } = string.Empty;
    }
}
