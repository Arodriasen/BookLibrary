# Mi Biblioteca

![Build](https://github.com/Arodriasen/BookLibrary/actions/workflows/build.yml/badge.svg)

Aplicación de escritorio para Windows que permite catalogar tu biblioteca personal escaneando o escribiendo el ISBN de cada libro. Busca automáticamente título, autor, editorial, año y cubierta, y guarda todo en una base de datos local (SQLite) en tu propio equipo.

## Características

- Alta por ISBN (con lector de códigos de barras USB o escribiéndolo a mano). Acepta ISBN-10 e ISBN-13 y prueba ambas variantes.
- Alta rápida: una barra siempre visible donde escaneas un ISBN tras otro y cada libro se añade al momento, sin abrir ningún diálogo.
- Búsqueda en seis fuentes públicas, en orden, hasta encontrar el libro: Open Library, Google Books, Open Library Search, Crossref, Library of Congress y British Library. Ninguna necesita clave de API; opcionalmente puedes poner en Ajustes tu propia clave gratuita de Google Books, porque sin ella su cuota compartida suele estar agotada.
- Búsqueda por título y/o autor cuando el ISBN no da resultado (o el libro no tiene), con la lupa junto al título o al autor, eligiendo la edición correcta entre los resultados (y pudiendo cambiarla después con "Elegir otro resultado").
- Ficha con cubierta, título, autor, editorial, año, género, idioma y notas, editable a mano (incluida la cubierta).
- Estado de lectura (pendiente, leyendo, leído, con la fecha en que lo terminaste), puntuación de 1 a 5 estrellas y etiquetas libres (favorito, firmado...), visibles en cada tarjeta.
- Préstamos: a quién le has dejado un libro y desde cuándo, visible en la tarjeta.
- Lista de deseos, separada de la biblioteca, con un botón para pasar el libro a la biblioteca cuando lo consigues.
- Búsqueda dentro de la biblioteca por título, autor, ISBN, editorial, etiqueta, género o a quién está prestado; filtros por estado, puntuación, etiqueta, autor, editorial, año, préstamo, género e idioma; y ordenación por título, autor, año, fecha de alta o puntuación.
- Papelera: los libros eliminados se conservan 7 días antes de borrarse para siempre, con opción de restaurarlos mientras tanto.
- Importación desde Excel/CSV (tu propia lista o la de otra app): eliges qué columna es cada campo y revisas los libros antes de importarlos, con aviso de los que ya tienes. Exportación a Excel (.xlsx, con las cubiertas) o CSV con todos los campos, que se puede volver a importar tal cual.
- Estadísticas: libros leídos, en curso y pendientes, páginas leídas, leídos por año y reparto por autor, género, idioma y etiqueta.
- Detector de duplicados (mismo ISBN aunque esté en formato de 10 y de 13 dígitos, o mismo título y autor), con una ventana donde ves las cubiertas y eliges cuál conservar.
- Copia de seguridad con un clic desde Ajustes (con aviso si hace más de 30 días de la última) y compactado de la base de datos.
- Varias bibliotecas: cada una es un archivo `.db` independiente. Puedes abrir otra, crear una nueva o renombrar el archivo desde Ajustes sin cerrar la app.
- Atajos de teclado para todo lo habitual (F1 muestra la lista).
- Aviso dentro de la app cuando hay una versión más nueva en GitHub, con enlace de descarga.
- Registro de errores dentro de la app (icono ⚠ en la barra de herramientas) para diagnosticar problemas, por ejemplo cuando una búsqueda por ISBN falla.
- Todos los datos se guardan localmente: no hay cuentas ni servidores propios.

## Requisitos

- Windows 10/11 de 64 bits.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) para compilar el proyecto (no hace falta si solo vas a ejecutar un `.exe` ya publicado).

## Descargar

Si solo quieres usar la app, descarga `BookLibrary.exe` de la [última release](https://github.com/Arodriasen/BookLibrary/releases/latest). No necesita instalación ni tener .NET instalado, y la propia app te avisará cuando salga una versión nueva.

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

[PolyForm Noncommercial 1.0.0](LICENSE.md): puedes usar, estudiar, modificar y compartir este código para fines **no
comerciales** (uso personal, estudio, aficiones, o en organizaciones sin ánimo de lucro, educativas o públicas),
manteniendo el aviso de copyright. **No se permite usarlo para ganar dinero** (venderlo, cobrar por él o usarlo en un
producto o servicio comercial). Para un uso comercial, pide permiso al autor.

