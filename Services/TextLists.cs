using System;
using System.Collections.Generic;
using System.Linq;

namespace BookLibrary.Services
{
    // Autores, géneros y etiquetas se guardan como un único texto separado por comas (así llegan
    // de las APIs cuando un libro tiene varios: "Borges, Bioy Casares", "Novela, Ficción"). Aquí
    // está el criterio común para separarlos y compararlos, igual que SplitGenres/SplitTags en
    // VideoGameLibrary: sin espacios sobrantes, sin vacíos y sin distinguir mayúsculas.
    public static class TextLists
    {
        public static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        public static string[] Split(string? text) =>
            (text ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        // "Novela,novela , Ensayo" → "Novela, Ensayo": se queda la primera forma escrita de cada valor
        public static string Normalize(string? text) =>
            string.Join(", ", Split(text).Distinct(Comparer));

        // Valores distintos de una lista (sin distinguir mayúsculas), usando para cada uno la forma
        // más habitual: si 5 libros dicen "Ficción" y 1 "ficción", la opción que se muestra es "Ficción"
        public static List<string> DistinctPreferringMostCommon(IEnumerable<string> values) =>
            values
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v.Trim())
                .GroupBy(v => v, Comparer)
                .Select(g => g.GroupBy(v => v).OrderByDescending(s => s.Count()).First().Key)
                .ToList();
    }
}
