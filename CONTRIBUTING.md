# Contribuir a BookLibrary

Gracias por el interés en el proyecto. Esta guía cubre lo mínimo para levantar el
entorno, correr los tests y enviar cambios.

## Poner el proyecto en marcha

1. Requisitos: Windows 10/11 de 64 bits y el [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Clona el repositorio y abre `BookLibrary.sln` con Visual Studio 2022, o desde consola:
   ```
   dotnet run --project BookLibrary.csproj
   ```
3. Al primer arranque la app pedirá crear o elegir un archivo `.db` de prueba.

## Correr los tests

El proyecto `BookLibrary.Tests` (xUnit) cubre `BookRepository` (contra un archivo SQLite
temporal), la exportación a CSV y las utilidades de ISBN de `BookApiService`
(normalización y conversión entre ISBN-10 e ISBN-13):

```
dotnet test BookLibrary.Tests\BookLibrary.Tests.csproj
```

El CI (`.github/workflows/build.yml`) compila, verifica el formato y corre estos tests
en cada push a `master`/`features/*` y en cada Pull Request contra `master` — un PR con
el build en rojo no se puede fusionar con garantías.

## Estilo de código

El repositorio incluye un `.editorconfig` en la raíz con la indentación y convenciones
del proyecto (Visual Studio y VS Code lo aplican automáticamente al escribir o dar
formato). El CI ejecuta `dotnet format BookLibrary.sln --verify-no-changes` y falla
si algo no cumple el `.editorconfig` (imports desordenados, fin de línea, etc.). Antes de
subir cambios, corrige cualquier aviso en local con:

```
dotnet format BookLibrary.sln
```

## Cambios en el modelo de datos

La base de datos se gestiona con migraciones de EF Core, que la app aplica sola al abrir
cada biblioteca. Si cambias `Models\Book.cs` o `Data\BookDbContext.cs`, genera una
migración nueva y pasa el formateador (las migraciones generadas pueden salir con BOM,
que el `.editorconfig` no admite):

```
dotnet ef migrations add NombreDelCambio
dotnet format BookLibrary.sln
```

## Publicar una versión

Las releases las genera `.github/workflows/release.yml` al subir un tag `vX.Y.Z`: pasa los
tests, publica el `.exe` (un solo archivo, sin necesidad de .NET) y crea la release en GitHub.
El tag tiene que coincidir con `<Version>` de `BookLibrary.csproj` (el workflow lo comprueba),
porque es lo que compara el aviso de nueva versión de la app.

```
git tag vX.Y.Z
git push origin vX.Y.Z
```

## Antes de abrir un Pull Request

- Que el proyecto compile y los tests pasen en local (`dotnet build` / `dotnet test`).
- No incluir rutas de disco personales, ni el archivo `config.json` ni ninguna base de
  datos `.db` propia — todo eso vive fuera del repo.
- Describe brevemente el qué y el porqué del cambio en la descripción del PR.

## Reportar un bug o proponer una idea

Abre un [issue](https://github.com/Arodriasen/BookLibrary/issues) describiendo qué
esperabas que pasara y qué pasó en realidad.
