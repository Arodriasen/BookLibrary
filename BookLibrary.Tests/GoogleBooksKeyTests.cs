using BookLibrary.Services;

namespace BookLibrary.Tests
{
    public class GoogleBooksKeyTests
    {
        [Fact]
        public void Sin_clave_la_url_de_Google_no_lleva_el_parametro_key()
        {
            Assert.Equal("https://www.googleapis.com/books/v1/volumes?q=isbn:123&maxResults=1",
                BookApiService.BuildGoogleUrl("q=isbn:123&maxResults=1", ""));
        }

        [Fact]
        public void Con_clave_se_añade_al_final_y_escapada()
        {
            Assert.Equal("https://www.googleapis.com/books/v1/volumes?q=isbn:123&key=abc%2B%2F1",
                BookApiService.BuildGoogleUrl("q=isbn:123", "abc+/1"));
        }

        [Fact]
        public async Task Probar_una_clave_vacia_no_llama_a_Google()
        {
            var (ok, message) = await BookApiService.TestGoogleApiKeyAsync("   ");

            Assert.False(ok);
            Assert.Contains("Escribe una clave", message);
        }

        // La clave se guarda cifrada con DPAPI en config.json: nunca en texto plano
        [Fact]
        public void La_clave_se_cifra_y_se_descifra()
        {
            var stored = App.Protect("mi-clave-secreta");

            Assert.NotEqual("mi-clave-secreta", stored);
            Assert.DoesNotContain("mi-clave-secreta", stored);
            Assert.Equal("mi-clave-secreta", App.Unprotect(stored));
        }

        [Fact]
        public void Una_clave_en_texto_plano_se_lee_tal_cual()
        {
            // config.json editado a mano: Unprotect no debe fallar
            Assert.Equal("clave-a-mano", App.Unprotect("clave-a-mano"));
            Assert.Equal(string.Empty, App.Unprotect(string.Empty));
        }
    }
}
