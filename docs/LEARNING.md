# Guía de estudio

Abre `Pinveil.sln` en Visual Studio y ejecuta el proyecto `Pinveil`. Si ya hay una instancia en la bandeja, ciérrala primero con **Exit Pinveil** para que el mutex permita iniciar la sesión de depuración.

| Orden | Archivo y punto de interrupción | Qué observar |
| --- | --- | --- |
| 1. Punto de entrada | [Program.cs](../src/Pinveil/Program.cs), `Main` | Cómo entra el proceso, por qué el hilo es STA y qué ocurre al iniciar una segunda instancia. |
| 2. Inicialización de Avalonia | [Program.cs](../src/Pinveil/Program.cs), `BuildAvaloniaApp`; [App.axaml.cs](../src/Pinveil/App.axaml.cs), `Initialize` | Qué selecciona `AppBuilder` y dónde se cargan el tema y los estilos de [App.axaml](../src/Pinveil/App.axaml). |
| 3. Ciclo de vida | [App.axaml.cs](../src/Pinveil/App.axaml.cs), `OnFrameworkInitializationCompleted` y `Exit` | Cómo se compone el objeto `Application` y por qué cerrar visualmente una `Window` deja viva la bandeja. |
| 4. Ventanas y controles | [BoardWindow.axaml.cs](../src/Pinveil/Views/BoardWindow.axaml.cs), constructor; [NoteCard.axaml.cs](../src/Pinveil/Views/NoteCard.axaml.cs) | Qué aporta `Window` como superficie del escritorio y qué aporta `UserControl` como tarjeta reutilizable. |
| 5. XAML | [BoardWindow.axaml](../src/Pinveil/Views/BoardWindow.axaml), [NoteCard.axaml](../src/Pinveil/Views/NoteCard.axaml), [SettingsWindow.axaml](../src/Pinveil/Views/SettingsWindow.axaml) y [Opal.axaml](../src/Pinveil/Styles/Opal.axaml) | Cómo se combinan paneles, estilos, plantillas y bindings compilados. Los diálogos usan el mismo marco mediante `DialogChrome`. |
| 6. ViewModels y bindings | [NoteViewModel.cs](../src/Pinveil/ViewModels/NoteViewModel.cs), `Changed`, y [ObservableObject.cs](../src/Pinveil/ViewModels/ObservableObject.cs), `Notify` | Edita y revierte el título. Sigue `DataContext`, el binding bidireccional, `INotifyPropertyChanged` y `CanExecuteChanged` de [RelayCommand.cs](../src/Pinveil/ViewModels/RelayCommand.cs). Añade una tarea y compara la notificación de la colección con la de una tarea individual. |
| 7. Servicios | [BoardViewModel.cs](../src/Pinveil/ViewModels/BoardViewModel.cs), `ToggleVisibility`; [NoteRepository.cs](../src/Pinveil/Services/NoteRepository.cs), `Commit` | Guarda una nota, modifica su edición y ocúltala. Compara el ViewModel con el objeto que utiliza el repositorio. |
| 8. Persistencia | [JsonStore.cs](../src/Pinveil/Services/JsonStore.cs), `Load`, `Recover` y `Write`; [PreferencesJsonConverter.cs](../src/Pinveil/Services/PreferencesJsonConverter.cs), `Read` | Sigue la serialización, el reemplazo y la migración de preferencias. [StorageTests.cs](../tests/Pinveil.Tests/StorageTests.cs) usa un directorio temporal. |
| 9. Atajos globales | [WindowsHotkey.cs](../src/Pinveil/Infrastructure/WindowsHotkey.cs), `TryRegister` y `WindowProc` | Comprueba el ID del registro, el flag `MOD_NOREPEAT` y el paso de un mensaje de Win32 al hilo de interfaz mediante el Dispatcher. |
| 10. Animaciones | [BoardWindow.axaml.cs](../src/Pinveil/Views/BoardWindow.axaml.cs), `StartAnimation`; [CardVisibilityTransition.cs](../src/Pinveil/Views/CardVisibilityTransition.cs), `UpdateAsync`; [SingularityEffect.cs](../src/Pinveil/Views/SingularityEffect.cs), `Start` | Sigue la transición del tablero y la de una tarjeta. Al borrar, la tarjeta saliente permanece en la vista mientras se ejecutan los fotogramas clave del compositor. |

Para seguir un flujo completo, crea una checklist, guarda una tarea, modifica su estado y oculta la nota. Revisa las instantáneas guardada y editable antes de restaurarla. Así se conectan los bindings, los comandos y la escritura JSON en un solo recorrido.

Para distinguir la previsualización del guardado, pon un punto de interrupción en `BoardWindow.SetBackgroundTransparency` y otro en `App.ApplyPreferences`. Mueve el deslizador de transparencia y compara qué puntos se activan al elegir **Cancel** o **Apply**.
