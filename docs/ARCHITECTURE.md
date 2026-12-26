# Arquitectura de Pinveil

Pinveil contiene un proyecto de escritorio y un proyecto xUnit. La separación por carpetas permite seguir el flujo en Visual Studio sin saltar entre bibliotecas. La composición es explícita en `App.axaml.cs`; las clases reciben las dependencias que usan mediante constructores o delegados.

| Componente | Responsabilidad |
| --- | --- |
| `Program.cs`, `App.axaml` y `App.axaml.cs` | Arranque, instancia única por sesión de Windows, tema, composición de objetos, bandeja y salida explícita. |
| `Models/` | Registros con los datos persistidos de notas, tareas y preferencias. |
| `ViewModels/` | Estado editable de la sesión, cambios pendientes, comandos y selección entre tablero y notas ocultas. |
| `Views/` y `Styles/` | Ventanas, tarjetas reutilizables, foco, layout y animaciones. |
| `Services/` | Operaciones sobre las versiones guardadas, serialización JSON y recuperación. |
| `Infrastructure/` | Registro del atajo global y preferencia de inicio automático mediante API de Windows. |

## Inicio, interacción y salida

1. `Program.Main` adquiere un mutex en la sesión de Windows e inicia Avalonia en un hilo STA. `AppBuilder` selecciona el backend y crea `App`.
2. `App` carga las preferencias y notas, construye el tablero, instala el icono de bandeja y registra el atajo. El argumento `--background` se usa en el inicio automático.
3. Una ventana Win32 de solo mensajes recibe `WM_HOTKEY`. `WindowsHotkey` pasa la acción al Dispatcher de Avalonia y el tablero alterna entre visible y oculto. `MOD_NOREPEAT` evita la repetición al mantener el atajo.
4. Los bindings bidireccionales envían la edición a cada ViewModel. `INotifyPropertyChanged` actualiza la vista y `ICommand.CanExecute` controla el botón de guardado.
5. La salida explícita consulta los borradores visibles y ocultos y permite guardarlos conjuntamente, descartarlos o cancelar. Después se desregistra el atajo, se destruye la ventana de mensajes y se retira el icono.

## Cambios pendientes y persistencia

`NoteViewModel` compara título, cuerpo, color y secuencia de tareas con una instantánea guardada cuando se edita o se confirma un guardado. Conserva el resultado en `IsDirty` y notifica únicamente los cambios de estado. Una nota nueva permanece en memoria hasta guardarla. Al ocultar una nota guardada, `NoteRepository` escribe el nuevo estado de visibilidad usando el contenido ya persistido. Los ViewModels sobreviven al cambio de sección y al cierre visual del tablero.

`JsonStore` guarda todo el documento en `%LocalAppData%\Pinveil\pinveil.json` en la edición portable y en `ApplicationData.Current.LocalFolder` en MSIX. `WindowsPackage` selecciona la carpeta al detectar la identidad del proceso. Escribe en un temporal del mismo directorio, vacía el búfer a disco y reemplaza el archivo principal conservando `pinveil.json.bak`. Valida la versión del esquema y los datos al cargar. Ante daños conserva el archivo original antes de restaurar una copia válida. Si la recuperación falla, bloquea las escrituras de la sesión e informa del problema. Una versión de esquema desconocida también bloquea las escrituras, incluso si existe una copia antigua. El repositorio confirma los cambios en memoria una vez completada la escritura.

`PreferencesJsonConverter` admite los ajustes de versiones de desarrollo anteriores. Migra `animations` a **Balanced** o **Instant** y conserva la intención del antiguo `darkerOverlay` mediante un 11 % de transparencia si estaba activado. El valor predeterminado es 50 %. Las animaciones especiales quedan activadas cuando falta `specialAnimations`.

## Integración de Windows y presentación

- Al cambiar el atajo, se registra primero la nueva combinación con otro ID. Si hay conflicto, la combinación anterior continúa disponible. El menú de bandeja también permite abrir el tablero y acceder a Settings.
- El inicio automático portable escribe una entrada con el ejecutable actual en `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Para MSIX, `WindowsStartup` utiliza la tarea de arranque declarada en el manifiesto y respeta las decisiones de Windows. La opción está deshabilitada inicialmente en ambos casos.
- El tablero usa el área de trabajo del monitor en el que está el cursor. Convierte los píxeles a unidades lógicas con la escala del monitor. Un `WrapPanel` distribuye las tarjetas y el `ScrollViewer` permite recorrer las filas.
- La vista enumera las tarjetas directamente desde los contenedores realizados del `ItemsControl`. Las comprobaciones de visibilidad y animación no necesitan visitar los editores, tareas e iconos de cada tarjeta.
- **Balanced** conserva la animación original de las tarjetas visibles mediante un temporizador del Dispatcher. **Instant** muestra y oculta el tablero de inmediato.
- **Smooth** calcula las posiciones una vez y anima `Offset`, `Scale` y `Opacity` en el compositor. En Windows, el backend nativo de Avalonia adapta la cadencia de renderizado a la pantalla y al hardware. La ruta de compatibilidad del propio backend puede tener una cadencia menor. Al invertir el movimiento, el compositor reutiliza el valor del último fotograma y se cancela la acción de cierre anterior. El Dispatcher solo inicia el lote y finaliza la transición. La espera de finalización es cancelable y se realiza una sola vez por transición.
- **Background transparency** actualiza el alfa del pincel de fondo durante la previsualización. Solo **Apply** persiste `backgroundTransparency`. Cerrar Settings recupera el valor guardado. La opacidad del contenedor sigue reservada para las transiciones del tablero completo.
- `CardVisibilityTransition` mantiene una colección propia de la vista. En una salida convencional conserva temporalmente la tarjeta. En Singularity toma una captura y retira el control del layout desde el principio. En ambos casos mide las posiciones anteriores y finales (FLIP) y traslada las tarjetas restantes con transformaciones. El contenedor mantiene el ancho del área de notas durante el desplazamiento. Cambiar de sección, ocultar el tablero o iniciar otra acción durante la transición sincroniza la vista con el estado actual sin revertir la escritura.
- `Styles/Opal.axaml` centraliza las superficies, la tipografía, las geometrías y el tema de botones. Settings y los diálogos comparten `DialogChrome`. El contenido redondeado y su sombra se dibujan dentro de una ventana transparente sin decoraciones. El encabezado captura el puntero y usa las coordenadas de pantalla de Avalonia para arrastrar la ventana.
- Los efectos especiales tienen una preferencia independiente y se omiten en **Instant**. `NoteCard` usa el estado `IsDirty` para iniciar un pulso de opacidad en el compositor. La fase se conserva mientras se edita y el pulso se cancela al guardar, recuperar el contenido original o dejar de ver la tarjeta.
- Tras confirmar la escritura de un borrado, `SingularityEffect` conserva una captura de la tarjeta en una capa visual independiente y ejecuta la implosión durante 560 ms. Un `CompositionCustomVisualHandler` interpola escala desigual, rotación y opacidad con el reloj del compositor e invalida la región original para borrar los píxeles anteriores. La redistribución comienza en la fase de contracción acelerada y finaliza junto al efecto. La capa se retira después de que el compositor alcance el último estado y procese un lote de renderizado. La captura se libera tras la retirada. Si se deshabilitan los efectos especiales, el borrado usa la transición corta.

Avalonia, su backend de escritorio y Fluent Theme son las dependencias directas de la aplicación. El almacenamiento usa `System.Text.Json` y la interoperabilidad usa la biblioteca estándar de .NET.

## Medición de animaciones

En Windows 11 x64, con una RTX 3060 Ti y una pantalla configurada a 1920 × 1080 y 280 Hz, se probaron transiciones con cinco tarjetas. Se midieron seis aperturas y seis cierres por modo, tras dos ciclos de calentamiento. Un observador temporal contó llamadas a `CompositionCustomVisualHandler.OnRender` con marcas de tiempo distintas, sin solicitar repintados por su cuenta.

| Modo | Apertura, callbacks/s | Cierre, callbacks/s | Ticks del temporizador de UI por apertura |
| --- | ---: | ---: | ---: |
| Balanced | 43,0 | 44,2 | 12–16 |
| Smooth | 250,1 | 251,7 | 0 |

Se comprobó que **Instant** cambia la visibilidad dentro de la misma llamada y que **Balanced** y **Smooth** alcanzan el estado correcto después de invertir la transición varias veces. Las cifras reflejan la cadencia observada en el compositor de Avalonia. La presentación física y los monitores de 144, 165 y 240 Hz quedan pendientes de medición.
