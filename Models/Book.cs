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
    }
}
