using BookLibrary.Services;

namespace BookLibrary.Tests
{
    public class IsbnTests
    {
        [Theory]
        [InlineData("978-84-376-0494-7", "9788437604947")]
        [InlineData(" 84 376 0494 7 ", "8437604947")]
        [InlineData("0-8044-2957-x", "080442957X")]
        public void NormalizeIsbn_quita_separadores_y_pone_la_X_en_mayuscula(string raw, string expected)
        {
            Assert.Equal(expected, BookApiService.NormalizeIsbn(raw));
        }

        [Theory]
        [InlineData("0306406152", "9780306406157")]
        [InlineData("843760494X", "9788437604947")]
        [InlineData("080442957X", "9780804429573")]
        public void ConvertIsbn10To13_calcula_el_digito_de_control(string isbn10, string expected)
        {
            Assert.Equal(expected, BookApiService.ConvertIsbn10To13(isbn10));
        }

        [Theory]
        [InlineData("9780306406157", "0306406152")]
        [InlineData("9788437604947", "843760494X")]
        [InlineData("9780804429573", "080442957X")]
        public void ConvertIsbn13To10_calcula_el_digito_de_control_incluida_la_X(string isbn13, string expected)
        {
            Assert.Equal(expected, BookApiService.ConvertIsbn13To10(isbn13));
        }

        [Fact]
        public void ConvertIsbn13To10_devuelve_null_si_no_empieza_por_978()
        {
            // Los ISBN-13 con prefijo 979 no tienen equivalente ISBN-10
            Assert.Null(BookApiService.ConvertIsbn13To10("9791032300824"));
        }

        [Theory]
        [InlineData("123")]
        [InlineData("12345678901")]
        public void Las_conversiones_devuelven_null_con_una_longitud_incorrecta(string isbn)
        {
            Assert.Null(BookApiService.ConvertIsbn10To13(isbn));
            Assert.Null(BookApiService.ConvertIsbn13To10(isbn));
        }
    }
}
