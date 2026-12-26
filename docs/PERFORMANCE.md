# Auditoría de rendimiento y memoria

## Alcance y entorno

Auditoría de Pinveil v0.1.0 realizada el 26 de diciembre de 2026 en Windows 11 Pro x64 (compilación 26300). Se compara la rama `fix/singularity-reflow` después de corregir la implosión con la misma rama tras optimizar la enumeración de tarjetas y el cálculo de cambios pendientes.

Estas mediciones históricas corresponden al código de optimización incorporado en v0.1.1, antes de añadir la proyección WinRT y el canal MSIX. Se conservan sus condiciones y limitaciones originales.

| Componente | Entorno |
| --- | --- |
| Procesador | AMD Ryzen 7 5800X, 8 núcleos y 16 procesadores lógicos |
| RAM | 31,9 GiB |
| GPU | NVIDIA GeForce RTX 3060 Ti, controlador 32.0.16.2147 |
| Pantalla | 1920 × 1080, 280 Hz configurados |
| Runtime | .NET 10.0.16, x64, Release self-contained |
| SDK | .NET 11.0.101, proyecto dirigido a .NET 10 y C# 14 |
| UI | Avalonia 11.3.24, Fluent, backend de Windows existente |

### Metodología reproducible

Se generó un ejecutable de diagnóstico self-contained en Release antes de cambiar el código. Utiliza los modelos, repositorio JSON, `BoardWindow`, controles, temas y animaciones reales de Pinveil y crea una bandeja de prueba y una ventana Win32 de atajo. La aplicación de arranque del banco de pruebas es independiente de `Pinveil.App` para dirigir todas las escrituras a una carpeta aislada. Las transiciones se solicitan programáticamente, así que su latencia se mide a partir de la llamada a la vista. La instancia personal quedó en ejecución y el banco no leyó ni modificó su archivo de notas.

- Durante el **reposo** se arrancó con cinco notas guardadas, se abrió el tablero sin interacción, se realizó una edición pendiente y se ocultó durante 600 segundos. Las comprobaciones confirmaron que ningún visual de pulso seguía activo al principio ni al final del reposo oculto.
- Para la **carga** se probaron 1, 5, 10, 25 y 50 notas alternando texto y checklists de cinco tareas. Se incrementó el conjunto en un mismo proceso, dejando estabilizar el tablero abierto y oculto. Se midió la llamada a `RequestShow` una vez por cantidad. La prueba refleja un proceso que ya había manejado los tamaños anteriores.
- Se ejecutaron **120 ciclos** completos de apertura y cierre por compilación, 20 por cada combinación de modo y efectos especiales. Los dos primeros de cada combinación se excluyeron de los percentiles de latencia y cadencia. En procesos separados se ejecutaron 24 ciclos de alta, edición, guardado, ocultación, restauración, Settings, confirmación de eliminación y comprobación de la colección. También se ejecutaron 24 eliminaciones instrumentadas y dos repeticiones de 48 ciclos con cinco notas por compilación para valorar la variabilidad del renderizado.
- Cada dos segundos se muestrearon `Process.WorkingSet64`, `PrivateMemorySize64`, tiempo de CPU, hilos y handles. Mediante Win32 `K32GetProcessMemoryInfo` con `PROCESS_MEMORY_COUNTERS_EX2` se obtuvo el Working Set privado y con `GetGuiResources` los objetos GDI y USER. `GC.GetTotalMemory(false)`, `GetGCMemoryInfo`, `GetTotalAllocatedBytes(false)` y `CollectionCount` proporcionaron las métricas administradas. Los contadores WMI de Windows `GPUEngine` y `GPUProcessMemory` se consultaron por PID aproximadamente cada cinco segundos.
- Para medir la **animación**, un `CompositionCustomVisualHandler` de observación pasivo registró las marcas de `Stopwatch` en `OnRender` sin pedir repintados por su cuenta. Se calculó el intervalo entre callbacks, el tiempo desde la solicitud al primer callback y las asignaciones administradas durante la ventana de observación. Para Singularity se midió el conjunto de confirmación, implosión y redistribución. Las cifras de cadencia corresponden al compositor de Avalonia y la presentación física requiere su propia medición.
- Se probó **PresentMon 2.6.1** (binario con SHA-256 verificado). ETW dio acceso denegado por los permisos del usuario actual. No se elevó el proceso ni se modificaron grupos de Windows. Por ello quedan sin medir los fotogramas efectivamente presentados por DXGI, los descartes de presentación y la latencia al panel.

Los CSV, marcas de fase y scripts del banco de pruebas están en `artifacts/performance-audit/` en el entorno local. Cada ejecución tiene su propio directorio y almacén JSON. La línea base se ejecutó desde una copia inmutable de su binario. Las dos pruebas de reposo coexistieron durante parte del trabajo, al igual que la instancia personal y el escritorio normal. Los resultados reflejan un equipo de uso real, con variaciones de carga entre fases. Se usaron procesos separados para cada escenario y el mismo procedimiento en ambas compilaciones.

Las definiciones de las métricas y las opciones de captura se pueden consultar en las referencias oficiales. [PROCESS_MEMORY_COUNTERS_EX2](https://learn.microsoft.com/en-us/windows/win32/api/psapi/ns-psapi-process_memory_counters_ex2), [GC.GetTotalAllocatedBytes](https://learn.microsoft.com/dotnet/api/system.gc.gettotalallocatedbytes), [GCMemoryInfo](https://learn.microsoft.com/dotnet/api/system.gcmemoryinfo), [PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md).

Para repetir una medición local desde la raíz del repositorio, se conservan las compilaciones `baseline` y `optimized`. Se puede lanzar un escenario con un nombre de salida nuevo y consultar posteriormente `samples.csv`, `phases.csv`, `gpu.csv` y los archivos de transiciones.

```powershell
& ./artifacts/performance-audit/Start-Probe.ps1 -Build optimized -Scenario idle -Name idle-repeat
```

## Cómo interpretar la memoria

| Métrica | Interpretación |
| --- | --- |
| **Working Set (WS)** | Páginas actualmente residentes en RAM, incluidas páginas de DLL y runtime compartibles con otros procesos. |
| **Private Working Set (PWS)** | Parte residente que es privada del proceso. |
| **Private Bytes (PB)** | Memoria virtual privada comprometida; incluye páginas que pueden estar fuera de RAM. |
| **Memoria administrada estimada** | Objetos asignados observados por `GC.GetTotalMemory(false)` sin provocar una recolección. Incluye objetos que todavía no han sido recogidos. |
| **Heap / compromiso del GC** | Tamaño del heap y páginas comprometidas observados en la última recolección. Pueden diferir de la estimación actual. |
| **GPU** | Compromiso y uso dedicado/compartido del proceso según los contadores WDDM. Se informa aparte de la RAM del proceso. |

La tasa de asignación mide el crecimiento del contador acumulado de bytes administrados por segundo. Su valor se puede comparar con el tamaño de objetos vivos para detectar acumulación. Se normaliza la CPU respecto a los 16 procesadores lógicos. El número de hilos incluye los hilos vivos en espera. Los muestreos y la observación añaden una pequeña carga propia (aprox. 0,03 MiB/s durante reposo), igual en ambas compilaciones. Un tamaño de última recolección de cero al arrancar indica que todavía no se ha producido una recolección.

## Mediciones antes y después

Todas las cifras de memoria están en MiB (1 MiB = 1.048.576 bytes). En las tablas, el orden es **línea base → optimizada**. Salvo indicación contraria, la memoria es la mediana de las muestras de la fase.

### Reposo con cinco notas

| Escenario | WS | PWS | PB | GC estimado | Heap última GC | GC comprometido |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Arranque oculto | 106,5 → 106,6 | 31,9 → 31,8 | 73,7 → 73,9 | 3,1 → 3,0 | 0,0 → 0,0 | 0,0 → 0,0 |
| Tablero abierto, limpio | 155,0 → 154,9 | 56,7 → 56,6 | 150,7 → 150,9 | 14,0 → 11,4 | 10,2 → 10,4 | 20,2 → 20,2 |
| Tablero abierto, pendiente | 168,2 → 167,1 | 69,9 → 67,2 | 163,0 → 159,8 | 17,8 → 17,8 | 10,2 → 10,4 | 20,2 → 20,2 |
| Oculto, 10 minutos completos | 180,0 → 179,2 | 78,8 → 78,1 | 167,2 → 169,1 | 18,1 → 18,5 | 10,8 → 10,8 | 32,2 → 32,2 |
| Oculto, últimos 60 s | 180,3 → 179,9 | 79,0 → 78,7 | 167,4 → 169,6 | 16,0 → 12,3 | 10,8 → 10,8 | 32,2 → 32,2 |

| Escenario | CPU del equipo (%) | Asignación (MiB/s) | GC G0/G1/G2 | Hilos | Handles | GDI / USER | GPU dedicada / compartida (MiB) | GPU máx. motor (%) |
| --- | ---: | ---: | --- | ---: | ---: | --- | --- | ---: |
| Arranque oculto | 0,137 → 0,312 | 0,026 → 0,026 | 0/0/0 → 0/0/0 | 28 → 28 | 591 → 592 | 33 / 27 → 33 / 27 | 8,8 / 0,7 → 8,8 / 0,7 | 0 → 0 |
| Tablero abierto, limpio | 0,098 → 0,371 | 0,030 → 0,030 | 0/0/0 → 0/0/0 | 54 → 54 | 695 → 698 | 36 / 38 → 36 / 38 | 71,7 / 4,0 → 71,2 / 4,1 | 0 → 0 |
| Tablero abierto, pendiente | 2,156 → 1,790 | 1,295 → 1,270 | 1/1/0 → 1/1/0 | 64 → 57 | 730 → 710 | 36 / 37 → 36 / 37 | 68,2 / 3,6 → 68,2 / 3,8 | 3 → 2 |
| Oculto, 10 minutos completos | 0,276 → 0,275 | 0,029 → 0,027 | 1/0/0 → 1/0/0 | 58 → 52 | 713 → 697 | 36 / 38 → 36 / 38 | 68,3 / 0,2 → 68,3 / 0,2 | 0 → 0 |
| Últimos 60 s | 0,224 → 0,438 | 0,029 → 0,027 | 0/0/0 → 0/0/0 | 58 → 52 | 713 → 697 | 36 / 37 → 36 / 37 | 68,3 / 0,2 → 68,3 / 0,2 | 0 → 0 |

El reloj monotónico registró **600,00 s → 600,01 s** de reposo oculto. El WS residente final en esta fase fue 180,3 → 179,9 MiB. La GPU comprometida mediana de los últimos 60 s fue 74,9 → 75,0 MiB. El número de pulsos activos de guardado al ocultar fue cero en las dos compilaciones. El monitor de GPU no registró actividad de motores en las muestras de reposo final.

### Capacidad del tablero

| Notas | WS | PWS | PB | GC estimado | CPU (%) | RequestShow (ms) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 138,3 → 137,9 | 41,2 → 40,8 | 136,4 → 135,8 | 6,2 → 6,1 | 0,122 → 0,097 | 284,3 → 274,1 |
| 5 | 171,3 → 171,3 | 69,4 → 69,8 | 166,6 → 167,4 | 14,2 → 11,8 | 0,171 → 0,122 | 121,8 → 122,1 |
| 10 | 206,5 → 195,4 | 101,7 → 91,1 | 203,3 → 193,4 | 30,2 → 21,6 | 0,415 → 0,464 | 86,2 → 66,8 |
| 25 | 236,0 → 229,0 | 129,9 → 123,4 | 226,1 → 220,4 | 61,1 → 51,7 | 0,391 → 0,195 | 344,1 → 178,6 |
| 50 | 301,0 → 297,9 | 193,9 → 191,2 | 289,3 → 285,7 | 102,1 → 94,7 | 0,780 → 0,879 | 502,9 → 377,4 |

El número de tarjetas realizadas coincidió con 1, 5, 10, 25 y 50 en ambas compilaciones. El panel actual realiza todas las tarjetas y mantiene su layout envolvente. En 25 y 50 tarjetas la apertura inicial del conjunto y la memoria administrada siguen siendo sensiblemente mayores que en el uso de cinco notas.

### Ciclos de apertura y cierre

Las medianas y percentiles se calculan sobre 18 ciclos por combinación tras descartar dos de calentamiento. Los intervalos de fotograma proceden de callbacks de render con timestamp distinto. Instant carece de una transición continua y no tiene una cadencia de animación interpretable.

| Modo / especiales | Primer callback al abrir p50 / p95 (ms) | Asignación por apertura (KiB p50) | Asignación por cierre (KiB p50) |
| --- | --- | ---: | ---: |
| Instant / Off | 7,7 / 9,2 → 6,1 / 8,6 | 23,9 → 16,0 | 8,0 → 8,0 |
| Instant / On | 7,6 / 9,2 → 6,2 / 8,2 | 24,0 → 16,0 | 8,0 → 7,9 |
| Balanced / Off | 35,1 / 36,4 → 32,6 / 39,1 | 311,6 → 175,6 | 299,6 → 159,6 |
| Balanced / On | 34,6 / 36,6 → 29,9 / 41,2 | 547,8 → 167,5 | 412,5 → 143,8 |
| Smooth / Off | 6,9 / 8,2 → 5,5 / 8,2 | 528,4 → 384,3 | 504,4 → 368,3 |
| Smooth / On | 7,3 / 8,3 → 5,8 / 8,1 | 754,0 → 376,2 | 620,4 → 368,3 |

| Modo / especiales | Apertura, intervalo p50 / p95 (ms) | Cierre, intervalo p50 / p95 (ms) | Callbacks/s apertura | Callbacks/s cierre |
| --- | --- | --- | ---: | ---: |
| Balanced / Off | 18,7 / 33,0 → 25,2 / 35,4 | 18,5 / 44,0 → 26,4 / 40,2 | 44,3 → 39,6 | 43,3 → 38,8 |
| Balanced / On | 17,8 / 34,6 → 28,3 / 38,8 | 17,8 / 43,5 → 30,3 / 39,4 | 45,2 → 37,0 | 43,9 → 34,5 |
| Smooth / Off | 5,1 / 7,5 → 6,9 / 7,6 | 7,0 / 7,6 → 7,1 / 7,6 | 186,7 → 170,1 | 156,2 → 144,9 |
| Smooth / On | 6,0 / 7,6 → 6,9 / 7,6 | 7,1 / 7,5 → 7,1 / 7,6 | 184,3 → 169,9 | 155,4 → 144,3 |

Se realizó una segunda medición consecutiva con cinco notas (8 ciclos por combinación, 6 analizados después del calentamiento, mismos procesos de fondo) para reducir la influencia de la carga de 50 tarjetas y comprobar la variabilidad de la cadencia. Esta repetición incorpora el ajuste visual de la scrollbar, que no cambia el motor de animación.

| Modo / especiales | Apertura p50 / p95 (ms) | Cierre p50 / p95 (ms) | Callbacks/s apertura | Callbacks/s cierre |
| --- | --- | --- | ---: | ---: |
| Balanced / Off | 19,0 / 32,5 → 28,5 / 46,3 | 22,8 / 32,2 → 28,5 / 34,2 | 50,5 → 36,7 | 46,5 → 38,9 |
| Balanced / On | 27,9 / 35,9 → 28,6 / 33,0 | 28,5 / 35,2 → 28,5 / 35,5 | 40,5 → 37,8 | 40,9 → 38,5 |
| Smooth / Off | 6,8 / 7,8 → 7,0 / 11,2 | 7,0 / 7,6 → 7,1 / 11,3 | 169,3 → 144,7 | 150,2 → 127,2 |
| Smooth / On | 6,8 / 8,2 → 7,2 / 11,4 | 7,0 / 7,6 → 7,2 / 11,5 | 165,0 → 127,8 | 153,4 → 120,7 |

Se repitió la prueba tras terminar ambas ventanas de reposo, invirtiendo el orden (optimizada primero, línea base después) y utilizando la corrección final de la scrollbar.

| Modo / especiales | Apertura p50 / p95 (ms) | Cierre p50 / p95 (ms) | Callbacks/s apertura | Callbacks/s cierre |
| --- | --- | --- | ---: | ---: |
| Balanced / Off | 28,5 / 32,5 → 28,4 / 32,6 | 28,1 / 32,3 → 28,2 / 32,3 | 38,6 → 40,3 | 39,9 → 38,9 |
| Balanced / On | 28,2 / 35,3 → 28,4 / 32,2 | 28,2 / 32,3 → 28,3 / 32,4 | 39,0 → 39,1 | 38,7 → 39,5 |
| Smooth / Off | 6,9 / 8,0 → 6,8 / 7,7 | 7,0 / 7,5 → 7,1 / 7,5 | 167,0 → 167,6 | 150,8 → 148,5 |
| Smooth / On | 6,8 / 7,5 → 6,8 / 7,6 | 7,1 / 7,5 → 7,1 / 7,5 | 173,0 → 168,5 | 148,6 → 151,2 |

La cadencia de Balanced está limitada por su temporizador y el despacho de UI. Smooth mantiene la interpolación en el compositor. En la carga larga y la primera repetición algunos intervalos fueron peores en la compilación optimizada. Al invertir el orden con ambas instancias de reposo cerradas se obtuvieron intervalos y cadencias muy cercanos en ambas compilaciones. Esto evidencia variabilidad entre ejecuciones y conserva la reducción de asignaciones observada. Los 280 Hz corresponden a la configuración del monitor. La presentación física requiere una captura ETW con permisos suficientes.

| 120 ciclos, tras carga de 50 notas | Línea base | Optimizada |
| --- | ---: | ---: |
| Asignación acumulada observada (MiB) | 80,8 | 44,8 |
| WS al inicio (MiB) | 307,2 | 306,8 |
| WS al final (MiB) | 307,3 | 301,9 |
| PB al inicio (MiB) | 298,2 | 298,7 |
| PB al final (MiB) | 301,8 | 281,9 |
| Handles al inicio | 719,0 | 723,0 |
| Handles al final | 710,0 | 710,0 |
| GC G0/G1/G2 | 6/2/1 | 3/1/1 |

### Edición, diálogos y eliminación repetida

| Métrica de los 24 ciclos | Línea base | Optimizada |
| --- | ---: | ---: |
| Asignación acumulada de los ciclos (MiB) | 575,31 | 522,91 |
| Asignación mediana por ciclo (MiB) | 23,23 | 21,77 |
| WS, antes / después | 155,2 / 208,5 | 162,6 / 208,6 |
| PB, antes / después | 160,0 / 182,0 | 164,5 / 185,4 |
| Memoria administrada estimada, antes / después | 13,6 / 19,0 | 11,3 / 21,4 |
| Handles, antes / después | 698,0 / 720,0 | 704,0 / 735,0 |
| Objetos GDI, antes / después | 36,0 / 42,0 | 36,0 / 42,0 |
| Objetos USER, antes / después | 38,0 / 40,0 | 38,5 / 42,0 |

Se comprobaron las referencias débiles sin forzar recolecciones al final de los ciclos. De los 48 objetos observados (ViewModels y controles eliminados) quedó viva una referencia, y de los 48 diálogos quedaron dos referencias en cada ejecución. El último grupo puede seguir siendo alcanzable por las variables de la máquina de estados asíncrona del propio banco. Cero de ocho visuales temporales de Singularity continuaron vivos en las dos compilaciones. Ninguna capa de salida permaneció conectada al tablero después de cada borrado. Estos resultados son evidencia de la liberación de las capas y de la ausencia de una acumulación de referencias en el escenario probado; no constituyen una prueba matemática de ausencia de fugas.

El crecimiento inicial de handles durante los primeros diálogos se estabilizó en las rondas siguientes. Después de los ciclos 6, 12, 18 y 24 se observaron respectivamente 727, 724, 725 y 724 handles en la línea base y 752, 745, 743 y 741 en la optimizada (mediana de las pausas de medición, redondeada). Los objetos GDI se mantuvieron en 42 durante las cuatro pausas de ambas ejecuciones. Al final del reposo oculto posterior, los handles descendieron a 717 y 727. La actividad de creación de ventanas elevó los recursos iniciales, pero estas muestras posteriores no muestran crecimiento monotónico por cada diálogo.

### Singularity y redistribución

24 eliminaciones adicionales por compilación, cuatro por combinación. Se confirmaron borrados reales en posiciones distintas del tablero con el diálogo y se comprobó el estado resultante y la retirada de la capa. Los intervalos incluyen los cambios de la confirmación y el desplazamiento de las tarjetas restantes.

| Modo / especiales | Asignación p50 (KiB) | Intervalo p95 (ms) | Intervalo p99 (ms) |
| --- | ---: | ---: | ---: |
| Instant / Off | 452,2 → 416,4 | — | — |
| Instant / On | 396,2 → 248,1 | — | — |
| Balanced / Off | 1403,5 → 927,5 | 6,8 → 10,5 | 7,4 → 11,1 |
| Balanced / On | 2113,0 → 1308,0 | 6,9 → 7,1 | 7,9 → 7,7 |
| Smooth / Off | 1120,8 → 848,3 | 7,5 → 7,5 | 17,2 → 12,3 |
| Smooth / On | 1940,0 → 1185,0 | 7,5 → 7,1 | 10,0 → 7,9 |

## Fuentes de trabajo innecesario y cambios aplicados

### 1. Recorrido de controles realizados

Se identificó una fuente de asignaciones en `BoardWindow.RefreshSaveGlows`, `VisibleCards` y `CardVisibilityTransition`: recorrer todos los descendientes del árbol visual para filtrar los `NoteCard`. Cada checklist contiene TextBoxes, botones, iconos, presentadores y subcontroles cuya visita no aporta información para la animación del tablero. La frecuencia de las comprobaciones de layout y la cantidad de tareas amplificaban este trabajo.

| Microprueba, 400 consultas con 50 tarjetas | Tiempo (ms) | Bytes administrados asignados |
| --- | ---: | ---: |
| Descendientes, línea base | 908,210 | 514 278 400 |
| Contenedores realizados, línea base | 0,888 | 16 000 |
| Contenedores realizados, repetición optimizada | 0,897 | 16 000 |

Se centralizó la enumeración en `CardVisibilityTransition.Cards` usando `ItemsControl.GetRealizedContainers` y el hijo de cada `ContentPresenter`. El acceso obtiene las mismas tarjetas sin examinar sus controles interiores. El benchmark mide estrategias de enumeración aisladas; los ahorros reales durante las transiciones se reflejan en la tabla anterior.

### 2. Estado de cambios pendientes

Antes, cada consulta a `IsDirty` podía crear un enumerador y una sucesión de objetos `NoteTask` para comparar con la instantánea guardada. Los bindings, comandos y comprobaciones del brillo repiten esa consulta incluso sin cambios desde la última evaluación. Además se notificaban varias propiedades derivadas en cada pulsación aunque conservaran su valor.

| Microprueba, 100.000 consultas sobre un checklist guardado | Línea base | Optimizada |
| --- | ---: | ---: |
| Tiempo (ms) | 19,309 | 5,908 |
| Bytes asignados | 33 600 000 | 0 |

Ahora `NoteViewModel` mantiene el resultado en memoria y lo actualiza al editar título, cuerpo, color o tareas y al confirmar un guardado. La comparación usa directamente identificador, texto, estado, orden y cantidad de tareas. Los cambios de disponibilidad del comando Guardar y del indicador visual solo se notifican al cambiar el estado, y el progreso de tareas solo cuando cambia el número de tareas o su estado de finalización. Una prueba nueva verifica las notificaciones, adiciones, eliminaciones y reversión de cambios.

### 3. Ciclo de vida y recursos revisados

- `NoteCard` cancela la animación de brillo al guardar, ocultar o separar la tarjeta y retira las suscripciones al cambiar de DataContext o árbol visual. El tablero detiene su temporizador Balanced y reinicia las animaciones Smooth cuando llega al estado final.
- `SingularityEffect` mantiene la captura únicamente hasta separar el visual y procesar el lote del compositor. Las referencias débiles de salida y las verificaciones de la capa no mostraron una retención acumulativa. La persistencia se confirma antes de animar una eliminación.
- Los diálogos de Settings retiran su suscripción a las preferencias al cerrar. El tablero y su modelo se mantienen intencionalmente durante la vida residente, conservando borradores y posición visual. Los atajos y la bandeja se liberan al finalizar el proceso.
- El repositorio JSON continúa escribiendo por operación explícita y conserva sus garantías de escritura. No se introdujo guardado automático ni se movió I/O al renderizado.

Se experimentó también con separar controles y cerrar la ventana de prueba oculta, conservando el modelo. En la línea base, tras haber cargado 50 notas, el WS mediano al ocultar fue de 287,2 MiB y tras cerrar la ventana de 282,5 MiB. La memoria dedicada de GPU fue 68,3 → 68,3 MiB. La liberación de la ventana redujo objetos GDI pero no aportó una caída sustancial inmediata de memoria; los recursos y caches del proceso siguen existiendo y el GC puede mantener páginas comprometidas. Se descartó recrear la ventana en cada apertura porque introduciría coste y complejidad sin una ventaja medida. No se añadieron GC.Collect periódicos, manipulación del WS, cambios de backend ni dependencias en producción.

## Resultado y limitaciones

- La apertura medida de 25 notas pasó de 344,1 a 178,6 ms (una reducción de 48,1 % en esta ejecución) y la de 50 de 502,9 a 377,4 ms.
- El tablero normal de cinco notas se mantuvo en 171,3 MiB de WS. En el último minuto oculto el WS fue 179,9 MiB, de los que 78,7 MiB eran privados. La referencia de 100 MiB de WS residente total en reposo sigue sin alcanzarse. La referencia de 200 MiB para uso normal de cinco notas sí se alcanzó.
- Durante los 120 ciclos observados, la asignación acumulada se redujo de 80,8 a 44,8 MiB. Los datos de handles, GC y referencias débiles permiten valorar estabilización; los caches, la recolección natural y las cargas concurrentes explican variaciones en WS.
- Se mantuvieron los tres modos, la opción de efectos especiales y la animación de eliminación corregida. La prueba inicial de ciclos de la línea base completó los 120 ciclos pero el banco tuvo un error de conversión de PathIcon al comenzar los diálogos. Se corrigió el banco y se ejecutaron ambos conjuntos de 24 operaciones de manera independiente.
- La corrección visual adicional de la checklist conserva el auto-ocultado de Fluent y reserva una columna de layout con un padding de 6 DIP para que los botones de eliminar no toquen la barra. Se comprobó la lista con 12 y con dos tareas y el desplazamiento hasta el final. Los ensayos largos de rendimiento preceden a este ajuste de espaciado; los mecanismos de animación y estado son idénticos.
- No se dispone de datos de presentación física de GPU ni se evaluaron otras tasas de refresco, otros equipos o escalados DPI. La cadencia capturada es la de callbacks del compositor. Las cifras de carga y microprueba no sustituyen un benchmark estadístico de hardware múltiple. Los resultados no certifican una publicación de Microsoft Store.
- La verificación final obtuvo una compilación Release correcta y 14 pruebas automatizadas aprobadas. La distribución portable self-contained para Windows x64 está en `artifacts/performance-optimized/Pinveil-0.1.0-win-x64/`. Los ZIP y datos de prueba permanecen fuera de Git.

Este informe conserva las medidas originales y los cambios de Singularity pendientes de revisión. Las optimizaciones se limitan a la enumeración de controles, al estado editable y al espaciado solicitado en la checklist. No se modificó la rama main ni se publicó una versión nueva.
