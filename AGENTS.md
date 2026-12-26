# Pinveil

## Arquitectura

- Mantén una aplicación Avalonia con MVVM y un proyecto separado de pruebas. Añade capas cuando exista una responsabilidad concreta que justifique su coste.
- Conserva los modelos y la persistencia independientes de Avalonia. Los ViewModels coordinan el estado editable y los comandos. Reserva el código de las vistas para foco, layout, ventanas y animaciones.
- Aísla Win32 y el registro de Windows en `Infrastructure`. Desregistra los atajos y libera los recursos desde el ciclo de vida explícito.
- Separa borradores en memoria, contenido guardado y visibilidad. Actualiza el estado guardado después de confirmar la escritura del JSON.
- Usa la biblioteca estándar y los controles existentes antes de añadir dependencias.

## Convenciones

- Escribe identificadores en inglés y comentarios técnicos en español. Explica las decisiones y los mecanismos que ayuden a estudiar el proyecto.
- Usa bindings compilados con `x:DataType`. Define alturas y separaciones compartidas en estilos, columnas o paneles.
- Mantén el README en inglés y las guías de arquitectura y aprendizaje en español.

## Verificación

- Ejecuta `dotnet build Pinveil.sln -c Release` y `dotnet test Pinveil.sln -c Release`.
- Añade pruebas focalizadas cuando cambien la detección de ediciones, la persistencia o el comportamiento de las notas.
- Comprueba en Windows los cambios de bandeja, atajos, DPI y ciclo de vida. Distingue las pruebas ejecutadas de las pendientes.
- Genera la distribución con `scripts/Publish-Windows.ps1`. Mantén binarios, datos de usuario y publicaciones fuera del control de versiones.
- Solicita revisión antes de publicar una release o integrar una rama en `main`.
