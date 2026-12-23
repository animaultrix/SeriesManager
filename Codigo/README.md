# SeriesManager 1.1

Biblioteca local para Windows 10 y 11 de 64 bits. Abre `SeriesManager.exe` desde una carpeta con permiso de escritura. Puedes usarla sin instalación, sin servidor y sin Internet. Mantén juntos el ejecutable, las DLL, el script Lua, MPV y Datos. El ejecutable de esta versión de prueba no lleva firma digital.

## Buscar y seguir viendo

En la biblioteca, escribe «Shippuden 493», «The Last» o «OVA». Pulsa el resultado para ver la ficha o saltar al capítulo resaltado con los demás en su orden original. Dentro de una ficha el buscador filtra sus capítulos en la temporada seleccionada. Usa **Ctrl+F** para buscar, **Intro** para abrir el primero y **Esc** para borrar la consulta. Se ignoran tildes y ceros iniciales. Buscar 27 encuentra también el doble 026-027.

Las líneas ámbar son avisos. Pulsa una para leerla y, si tiene enlace, pulsa **Ir a la ficha** o **Ir al capítulo**. En la biblioteca personalizada de Naruto hay un aviso después del 493 de Shippuden para ir a The Last y otro al final de la película para volver al 494. Los enlaces solo abren el destino. Pulsa **Ver** en la fila resaltada para reproducir ese capítulo.

Para escribir uno, abre **••• → Añadir aviso**. Escribe el mensaje, elige antes o después y, si quieres, selecciona el destino con el buscador. Para cambiarlo o borrarlo, abre la línea y pulsa **Editar aviso**. Puedes tener varios por capítulo. El aviso se mueve con su capítulo y se elimina con él. Si desaparece el destino, se conserva la anotación y puedes cambiar el enlace. Los avisos no suman capítulos ni cambian el progreso.

Junto a Continuar aparecen recordatorios del capítulo anterior visto y del siguiente. La biblioteca también muestra los avisos posteriores a la última entrada vista. La anotación original permanece en su sitio aunque ya hayas visto la película.

## Uso

1. Cierra el reproductor y la aplicación antes de copiar la carpeta completa a `J:\SeriesManager`. Abre la copia que quieras seguir usando. Cada copia conserva su propio progreso. No necesitas mover ningún vídeo.
2. En **Nueva ficha** elige tipo, título y portada opcional. Para seguimiento manual escribe el número de capítulos. Para importar deja 0 y pulsa **Importar carpeta**. El análisis incluye subcarpetas y omite enlaces de directorio. Repite la operación cuando añadas vídeos. No hay un servicio vigilando el disco.
3. Las temporadas son opcionales y se gestionan siempre dentro de la ficha. Para crear una serie por temporadas, deja el contador inicial en 0 y usa **+ Temporada**. Indica una cantidad para crear capítulos o deja 0 y elige su pestaña para importar en ella. Con **Todos**, se reconocen nombres como S02E03 y 2x03. Usa **Editar temporada** para renombrarla o eliminarla si está vacía. Puedes cambiar la temporada de una entrada en **•••**.
4. **+ Capítulos** crea una entrada o un bloque. Una película independiente puede ser una ficha de tipo Película con una entrada. Dentro de una serie elige Película, OVA o Especial, y arrastra la fila hasta el destino. También puedes escribir la posición en **•••**.
5. **Vincular** asocia un vídeo a una entrada manual. **•••** permite renombrar, cambiar la temporada, sustituir el enlace o quitar la entrada. Los cambios se aplican al catálogo. Los vídeos originales no se mueven, renombran ni borran. La portada se copia a Datos. Al quitar fichas se conservan las imágenes copiadas y el historial de sus identificadores para facilitar la recuperación.
6. Pulsa **Pendiente** o **Visto** para cambiar el estado. Esto restablece el punto de reanudación. El botón principal recupera la reproducción interrumpida más reciente de la serie o la primera entrada pendiente según el orden global, incluso al filtrar. Si esa entrada es manual permite marcarla como vista.
7. MPV se abre en una ventana aparte. **Espacio** pausa, **A** cambia el audio, **S** cambia los subtítulos, **F** alterna pantalla completa y **Q** sale. Las opciones dependen de las pistas disponibles. El programa registra la posición aproximadamente cada dos segundos y al salir. Solo el evento de fin de archivo marca la entrada como vista automáticamente. Cierra MPV antes de desconectar el disco.

## Importación comprobada

Las dos carpetas reales son planas. En `Naruto\naruto español entero` hay 217 AVI numerados del 001 al 220. Los archivos 026-027, 066 - 067 y 095 - 096 contienen pares. Cada par tiene una sola posición de reproducción y un solo estado, y suma dos capítulos. En `Naruto\naruto shipuden español entero` hay 500 MKV con el prefijo «Naruto Shippuden», del 001 al 500. No se asignan temporadas ficticias ni se descargan imágenes. Las portadas por defecto son ilustraciones generadas localmente.

Se reconocen números explícitos, dobles consecutivos y números simples. Las entradas nuevas se ordenan por temporada y número y se añaden al final. Las rutas se comparan sin distinguir mayúsculas dentro de cada serie. Si cambias de nombre o mueves un vídeo, vuelve a vincularlo antes de importar. Una entrada manual no se fusiona por número, ya que un especial podría compartirlo. Para mantener su progreso usa **Vincular**. Evita duplicar en varios discos la misma ruta desde la raíz. En esta versión se considera una sola referencia.

## Decisiones técnicas

- Los avisos son una lista opcional por capítulo en colecciones.json. El mensaje y la posición se guardan junto al GUID de la ficha o el capítulo de destino. Las versiones anteriores se leen directamente, sin migrar el progreso. Evita guardar fichas desde la versión 1.0 porque no reconoce el campo de avisos.
- El buscador local de `CatalogSearch.cs` sirve también para seleccionar destinos. `Notices.cs` gestiona las anotaciones. La marca vectorial se exporta con `Icono.ps1` a PNG e ICO en diez tamaños, entre 16 y 256 píxeles. La ventana y el ejecutable usan el mismo icono. Los accesos directos deben heredar el icono del ejecutable. Si uno deja de funcionar tras cambiar de equipo, abre `SeriesManager\SeriesManager.exe` en la unidad conectada.

- C# y WPF con [.NET 10 autocontenido](https://learn.microsoft.com/dotnet/core/deploying/), destino win-x64. El paquete contiene el runtime, con las bibliotecas nativas junto al ejecutable para evitar extraerlas en cada inicio. La solución es específica de Windows. [Electron](https://www.electronjs.org/docs/latest/tutorial/application-distribution) también permite distribuir una carpeta, a cambio de mantener Chromium y Node. Con [Tauri](https://v2.tauri.app/distribute/windows-installer/) habría que prever WebView2 en equipos desconectados. Se priorizó un único entorno de desarrollo y controles nativos. El coste es distribuir las actualizaciones de .NET con cada versión.
- `App/Library.cs` define las entidades con GUID permanentes, el orden, la importación y la resolución de archivos. Intenta primero la ruta relativa al programa, luego la ruta desde la raíz de su unidad y por último una coincidencia única en otros discos locales. Si los vídeos estaban en otra unidad al importar, se conserva su ruta desde la raíz. Se puede cambiar de letra manteniendo la estructura. Los vídeos siguen siendo externos a la aplicación.
- `App/Storage.cs` separa `Datos/colecciones.json` de `Datos/progreso.json`. El orden del array es el orden manual. Cada guardado escribe un temporal en el mismo directorio, vacía los búferes y reemplaza el destino tras preparar una copia .bak. La copia contiene la versión anterior o la inicial en el primer guardado. Un bloqueo impide dos escritores simultáneos. Si el JSON falla y la copia es válida se recupera al abrir y se conserva el original dañado. Si ambos fallan se detiene la apertura. Son copias locales de una generación. Conviene respaldar Datos aparte antes de actualizar o desconectar la unidad.
- `App/Player.cs` inicia [MPV](https://mpv.io/installation/) como proceso local. `seguimiento.lua` comunica posición y finalización por la salida estándar. No hay puerto, conexión de red obligatoria ni instalación de códecs. Se desactivan la configuración global, los scripts del usuario y la integración con descargadores. Se incluye el [paquete x64 de shinchiro](https://github.com/shinchiro/mpv-winbuild-cmake/releases/tag/20261210) y sus avisos. [Fuentes de MPV](https://github.com/mpv-player/mpv/tree/afd386480c). Para publicar el paquete a terceros revisa las licencias y la disponibilidad del código fuente correspondiente de los componentes incluidos.
- `App/MainWindow.xaml`, su código asociado, `Editing.cs`, `Form.cs` y `Art.cs` contienen la interfaz. La lista virtualiza las filas. El escaneo se realiza fuera del hilo de la interfaz.

## Proyecto en el disco portátil

Para ver las series abre el ejecutable de la carpeta principal SeriesManager. La biblioteca y el progreso están en Datos y el reproductor en MPV. El código de la aplicación y las pruebas están aquí, en Codigo. No necesitas compilar para usar el programa.

Desde PowerShell 7, ejecuta ./CompilarSinInternet.ps1 dentro de Codigo para generar la aplicación con el SDK y los paquetes del disco. El resultado se guarda en Codigo/dist/SeriesManager sin cambiar la aplicación en uso ni sus datos. Si cambia la letra, vuelve a ejecutar el mismo script para rehacer las rutas de compilación. Las herramientas de .tools quedan fuera de Git. Para preparar una copia obtenida de Git por primera vez, sigue las instrucciones de abajo.

## Compilación y pruebas

Desde el proyecto con PowerShell 7 en Windows x64, curl y tar con soporte 7z. La preparación inicial requiere red en el equipo de desarrollo. No instala nada globalmente. Los archivos de trabajo quedan en .tools.

```powershell
./Preparar.ps1
./Publicar.ps1
./.tools/sdk/dotnet run --project Tests -c Release --no-restore
```

Para crear una biblioteca inicial con las dos carpetas de J usa `./Publicar.ps1 -Naruto` en la primera publicación. Si ya hay Datos se cancela esta opción. La publicación normal actualiza el programa y conserva Datos. Para repetir las pruebas completas se requiere FFmpeg solo en desarrollo y las dos carpetas originales disponibles.

```powershell
ffmpeg -loglevel error -f lavfi -i testsrc=size=320x180:rate=25 -f lavfi -i anullsrc -t 6 -c:v mpeg4 -c:a aac .tools/prueba.mp4
./.tools/sdk/dotnet run --project Tests --no-restore -c Release -- --real --render --player
```

Las pruebas usan una biblioteca temporal, salvo la opción explícita --seed del empaquetador. Comprueban orden, duplicados, dobles, traslado, persistencia, recuperación, lectura de las carpetas reales, avisos y enlaces rotos, búsqueda, navegación WPF y MPV con un vídeo sintético y muestras reales. Para revisar una colección existente añade `--verify J:\SeriesManager`. La prueba trabaja sobre una copia temporal. La validación en este equipo no sustituye una prueba de cada versión de Windows.
