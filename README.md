# Mi Biblioteca

![Build](https://github.com/Arodriasen/BookLibrary/actions/workflows/build.yml/badge.svg)

Aplicación de escritorio para Windows que permite catalogar tu biblioteca personal escaneando o escribiendo el ISBN de cada libro. Busca automáticamente título, autor, editorial, año y cubierta, y guarda todo en una base de datos local (SQLite) en tu propio equipo.

## Características

- Alta por ISBN (con lector de códigos de barras USB o escribiéndolo a mano). Acepta ISBN-10 e ISBN-13 y prueba ambas variantes.
- Búsqueda en seis fuentes públicas, en orden, hasta encontrar el libro: Open Library, Google Books, Open Library Search, Crossref, Library of Congress y British Library. Ninguna necesita clave de API.
- Ficha con cubierta, título, autor, editorial, año y notas, editable a mano (incluida la cubierta).
- Búsqueda dentro de la biblioteca por título, autor, ISBN o editorial.
- Exportación de la biblioteca a Excel (.xlsx, con las cubiertas) o CSV.
- Varias bibliotecas: cada una es un archivo `.db` independiente que puedes abrir o crear al arrancar.
- Todos los datos se guardan localmente: no hay cuentas ni servidores propios.

## Requisitos

- Windows 10/11 de 64 bits.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) para compilar el proyecto (no hace falta si solo vas a ejecutar un `.exe` ya publicado).

## Compilar y ejecutar

1. Clona el repositorio.
2. Para probarlo directamente sin generar un ejecutable:
   ```
   dotnet run --project BookLibrary.csproj
   ```
3. Para generar un `.exe` autocontenido (no necesita tener .NET instalado en el equipo donde se ejecute):
   ```
   dotnet publish BookLibrary.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
   ```
   El ejecutable quedará en la carpeta `publish\BookLibrary.exe`.

También puedes abrir `BookLibrary.sln` directamente con Visual Studio 2022.

> **Nota:** al no estar firmado digitalmente, Windows SmartScreen puede mostrar un aviso la primera vez que ejecutes el `.exe` ("Más información" → "Ejecutar de todas formas").

## Primer uso

Al arrancar por primera vez, la app te pedirá elegir o crear el archivo de base de datos (`.db`) donde se guardará tu biblioteca. La próxima vez abrirá directamente la última que usaste (la ruta se guarda en `%AppData%\BookLibrary\config.json`).

## Tecnologías

WPF (.NET 8), Entity Framework Core + SQLite, CommunityToolkit.Mvvm, MaterialDesignInXAML, ClosedXML.

## Licencia

Este proyecto se distribuye bajo la licencia MIT — ver [LICENSE](LICENSE).
