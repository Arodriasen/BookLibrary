using Microsoft.EntityFrameworkCore.Design;

namespace BookLibrary.Data
{
    // Solo la usan las herramientas de EF Core en tiempo de diseño (dotnet ef migrations add/...),
    // que necesitan crear un BookDbContext sin pasar por App.xaml.cs. La ruta no abre ningún
    // archivo real, solo hace falta para poder construir el contexto y leer el modelo.
    public class BookDbContextFactory : IDesignTimeDbContextFactory<BookDbContext>
    {
        public BookDbContext CreateDbContext(string[] args) => new BookDbContext("design-time.db");
    }
}
