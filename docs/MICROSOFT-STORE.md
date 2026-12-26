# Distribución de Pinveil en Microsoft Store

## Identidad y requisitos

Pinveil conserva una sola base de código para el ZIP portable y el MSIX. Los datos de identidad del paquete corresponden a la reserva proporcionada por el desarrollador.

| Campo | Valor |
| --- | --- |
| Package Identity Name | `znrdev.Pinveil` |
| Publisher | `CN=C46A5E97-019F-43F7-ACCB-2695DCAEEBBE` |
| Publisher Display Name | `znrdev` |
| Display Name | `Pinveil` |
| Application ID | `Pinveil` |
| Versión MSIX | `0.1.1.0` |
| Arquitectura | x64 |
| Dispositivo | Windows.Desktop |
| MinVersion | 10.0.17763.0 |

El manifiesto declara `runFullTrust` para la aplicación de escritorio de usuario estándar. Es necesario para la ventana flotante, bandeja, atajo Win32 y ciclo explícito. No solicita elevación ni declara capacidades de red, servicios o acceso amplio a archivos. El último segmento de la versión del paquete es cero para reservar el valor que administra Store.

El proyecto utiliza el SDK de Windows a través de la proyección WinRT de .NET para `ApplicationData`, `StartupTask` y los argumentos de activación. El ZIP y el MSIX incluyen el runtime de .NET 10.

Fuentes oficiales [lista de preparación para MSIX](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist), [StartupTask](https://learn.microsoft.com/uwp/api/windows.applicationmodel.startuptask), [versiones de Windows admitidas por .NET](https://learn.microsoft.com/dotnet/core/install/windows).

## Compilación y empaquetado

Desde la raíz del repositorio, con el SDK de .NET 10 o superior y MakeAppx de un SDK de Windows reciente:

```powershell
dotnet build Pinveil.sln -c Release
dotnet test Pinveil.sln -c Release
& ./scripts/Publish-Windows.ps1 -OutputDirectory artifacts/github-release
& ./scripts/Publish-Msix.ps1 -MakeAppx 'C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\makeappx.exe' -PortableDirectory artifacts/github-release/Pinveil-0.1.1-win-x64
```

También se puede obtener MakeAppx y SignTool mediante el paquete NuGet firmado de Microsoft `Microsoft.Windows.SDK.BuildTools`. Para esta publicación se usó la versión 10.0.26100.9457. Verificar el paquete con `dotnet nuget verify <archivo.nupkg> --all`, extraerlo y pasar la ruta al ejecutable x64 de MakeAppx.

`Publish-Msix.ps1` verifica que la versión del ejecutable coincida con la del manifiesto, prepara una carpeta temporal a partir de la distribución portable Release y ejecuta MakeAppx. El resultado `artifacts/microsoft-store/Pinveil-0.1.1-win-x64.msix` es el paquete sin firma destinado a Store. Los iconos de manifiesto se incluyen desde `packaging/StoreAssets/`.

Microsoft Store administra la firma de distribución. Para una prueba local se puede firmar **una copia** con un certificado temporal de firma de código cuyo sujeto coincida exactamente con el Publisher. Instalar su parte pública en Trusted People del equipo de prueba requiere permisos de administración. Ejecutar `Add-AppxPackage -Path <copia-firmada.msix>` y quitar la instalación y el certificado temporal al finalizar. Conservar el MSIX original para Partner Center.

Referencia [empaquetar con MakeAppx](https://learn.microsoft.com/windows/msix/package/create-app-package-with-makeappx-tool), [firmar un paquete MSIX](https://learn.microsoft.com/windows/msix/package/sign-app-package-using-signtool).

## Comportamiento de ambos canales

- El mutex `Local\Pinveil.Desktop` se mantiene entre versiones y canales para evitar dos escritores simultáneos y conflictos del atajo global. El registro Win32 de la combinación y la bandeja son comunes.
- El portable utiliza su entrada de inicio en HKCU. El paquete utiliza exclusivamente `StartupTask` con identificador `PinveilStartup`, inicialmente deshabilitado. Settings consulta el estado registrado por Windows y permite cambiarlo desde una acción explícita. Cuando Windows activa la tarea al iniciar sesión, Pinveil arranca oculto.
- El portable escribe en `%LocalAppData%\Pinveil\`. La edición empaquetada usa `ApplicationData.Current.LocalFolder`. Windows administra su almacenamiento por usuario y la actualización debe conservarlo. El desinstalador del paquete elimina ese almacenamiento. La edición portable conserva los datos aunque se borre el ejecutable.
- Los archivos `pinveil.json` y `pinveil.json.bak` comparten el esquema 1. Para migrar de un canal a otro, cerrar ambas aplicaciones, hacer una copia de seguridad de las dos carpetas y copiar los archivos deseados a la carpeta de destino. Para MSIX, consultar el nombre de familia de paquete con `Get-AppxPackage -Name znrdev.Pinveil`; su carpeta es `%LocalAppData%\Packages\<familia>\LocalState\`. No se realiza una migración automática ni se solicita la capacidad de virtualización deshabilitada.

## Validación local

En un entorno de prueba, comprobar inicio y cierre explícito desde bandeja, atajo desde otra aplicación, prevención de instancias adicionales, Settings (incluyendo inicio automático), los tres modos de animación, ambas clases de notas, guardado, restauración de visibilidad, eliminación, persistencia tras reiniciar y actualización a un paquete de versión superior con la misma identidad. Antes de desinstalar, conservar cualquier dato que interese.

Con Windows App Certification Kit instalado y en una sesión de administrador, puede validarse la copia firmada mediante `appcert.exe test -packagefullname <PackageFullName> -reportoutputpath <ruta.xml>`. El informe del entorno utilizado para esta entrega acompaña a los materiales de Store. La certificación definitiva corresponde a Partner Center.

Ver [Windows App Certification Kit](https://learn.microsoft.com/windows/uwp/debug-test-perf/windows-app-certification-kit) y [requisitos de recursos de la ficha](https://learn.microsoft.com/windows/apps/publish/publish-your-app/msix/screenshots-and-images).

### Resultado local de v0.1.1

MakeAppx 10.0.26100.9457 creó y extrajo el paquete de prueba correctamente. Se firmó una copia de prueba con un certificado temporal coincidente con la identidad oficial. La instalación fue rechazada por Windows con 0x800B0109 por la confianza del certificado a nivel de equipo. El registro de desarrollo alternativo fue rechazado con 0x80073CFF por la política de sideloading. Se retiró el certificado temporal de los almacenes del usuario y se conservaron los datos personales y la instancia residente.

Windows App Certification Kit y Windows Sandbox no estaban instalados. Quedan pendientes la instalación efectiva de MSIX, el arranque bajo identidad de paquete, StartupTask al iniciar sesión, persistencia y actualizaciones del paquete, desinstalación y WACK en un entorno de prueba habilitado. La edición portable y las funciones de la interfaz se verificaron por separado. Los resultados y el handoff están en `artifacts/microsoft-store/` del entorno local.
