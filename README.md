# OWLCMS Edu3D para Windows

## Escritorio · versión de prueba

**[Descargar OWLCMS Escritorio para Windows x64](https://github.com/Edu3D/owlcms4/releases/download/edu3d-escritorio-2026.12.17-beta.1/OWLCMS-Edu3D-Escritorio-x64.zip)** · [SHA-256](https://github.com/Edu3D/owlcms4/releases/download/edu3d-escritorio-2026.12.17-beta.1/OWLCMS-Edu3D-Escritorio-x64.zip.sha256) · [Guía de instalación y botoneras](windows/desktop/LEEME.txt)

Extrae el ZIP completo. Abre `OWLCMS.exe` para usar la aplicación directamente o ejecuta `Instalar.cmd` con la aplicación cerrada para crear el acceso directo. Se incluyen Java y el servidor local de competición con MQTT. Se necesitan .NET Framework 4.8 y [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/es-es/microsoft-edge/webview2/).

En **Ensayo**, pulsa **Abrir las dos ventanas** para trabajar con el locutor y la pantalla de decisiones del atleta. El centro de competición permite abrir, recuperar y cerrar las demás ventanas. Puedes mover cada una por separado y usar F11 para proyectarla. Las ventanas nativas de Windows muestran las vistas de OWLCMS mediante WebView2 y comparten la misma central.

**Competición** guarda su propia base en `%LOCALAPPDATA%\OWLCMS-Edu3D-Escritorio\datos`. Para traer una competición de otra instalación, exporta su JSON desde Preparación. Guarda una copia de la base de destino antes de importar. Prueba los dispositivos y el sonido en el equipo de competición.

### Reconstruir y comprobar la edición de escritorio

Con la distribución de producción de esta rama de CI en `owlcms/target/owlcms.zip`, ejecuta `windows\build.cmd desktop` desde la raíz en Windows x64 con JDK 25 y .NET Framework 4.8. El script usa el compilador de .NET Framework y comprueba el SHA-256 del [SDK de WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) antes de compilar. La primera ejecución necesita conexión para obtener el SDK. Valida las rutas, traducciones y configuración del launcher y genera el ZIP y su suma de verificación en `target`.

Para comprobar manualmente el ciclo del servidor, ejecuta `windows\desktop\tests\CheckServer.ps1 -Destination "ruta\OWLCMS-Edu3D-Escritorio"` desde PowerShell. Crea un perfil de prueba en `target`, importa el ejemplo del paquete, prueba un segundo arranque y comprueba el cierre de los puertos. No inicia los lectores físicos.

## Edición estable con navegador

**[Descargar el paquete Windows x64 con Java incluido](https://github.com/Edu3D/owlcms4/releases/latest/download/OWLCMS-Edu3D-Windows-x64.zip)** · [Guía de instalación y ensayo](windows/LEEME.txt)

Extrae el ZIP completo y abre `Instalar.cmd`. En el escritorio, **Ensayo** carga una competición de ejemplo en memoria. **Competicion** conserva los datos en el equipo. **Archivos** abre la carpeta con los enlaces del locutor y del atleta y el lector de botoneras.

Esta edición independiente de Edu3D modifica el [proyecto de Jean-François Lamy y colaboradores](https://github.com/jflamy/owlcms4) bajo la [licencia Non-Profit OSL 3.0](LICENSE.txt). Incluye el teclado opcional 1–6 del locutor, lectores USB independientes, configuración MQTT local, ajustes de hojas de cálculo y distribución propia para Windows. Las instrucciones del proyecto original que aparecen más abajo instalan su versión oficial.

Para reconstruir el ZIP de esta edición, parte de la distribución de producción de esta rama generada en CI en `owlcms/target/owlcms.zip`. Con un JDK 25 de Windows x64, ejecuta `windows\build.cmd` desde la raíz. El resultado y su SHA-256 se guardan en `target`. El flujo oficial de publicación de OWLCMS está destinado a los repositorios de la organización original.

## OWLCMS - Olympic Weightlifting Competition Management System

This free application is a fully-compliant weightlifting competition management system. 

It has been used to manage national championships and even continental championships, worldwide.

Yet it is simple enough to setup that you can use it to run a club or regional competition.

### Features, Downloads and Installation

- [Installation instructions for laptops](https://jflamy.github.io/owlcms4/#/010-RunningLocally/020-LocalDownloads) A control panel program is used to install, update and run the system.
- [Cloud Installation Instructions](https://jflamy.github.io/owlcms4/#/020-RunningInTheCloud/010-Fly) A web site is used to install the program on your own cloud instance.
- Please refer to the [Documentation](https://jflamy.github.io/owlcms4/#)


### Help, Issues, Feature Requests

- [Discussion list](https://groups.google.com/forum/#!forum/owlcms)  If you wish to discuss the program or ask questions, please add yourself to this discussion [group](https://groups.google.com/forum/#!forum/owlcms).  You can withdraw at any time.
- [Issues and Feature Requests](https://github.com/jflamy/owlcms4/issues)  Please use the `Issues` button at the top of this page to report issues.
- [Work in Progress and Priorities](https://github.com/users/jflamy/projects/2/views/7) Shows what we are working on and what is currently planned.

### Releases
The installation process uses either the [control panel](https://jflamy.github.io/owlcms4/#/010-RunningLocally/020-LocalDownloads) for local deployment, or the [cloud setup site](https://jflamy.github.io/owlcms4/#/020-RunningInTheCloud/010-Fly).
The following repositories contain the files used by these mechanisms (and the release notes).
- Stable releases are kept at https://github.com/owlcms/owlcms4/releases.
- Preliminary releases for testing and translation are located at https://github.com/owlcms/owlcms4-prerelease/releases.

### Licensing and Notes

This is free, as-is, no warranty *whatsoever* software. If you just want to run it as is for your own club or federation, just download from the [Releases](https://github.com/owlcms/owlcms4/releases) repository and go ahead. You should perform your own tests to see if the software is fit for your own purposes and circumstances.

If you host the software, package it, or modify it, the license *requires* you to make the full sources available, including your modifications and the corresponding building instructions available for free (see the [License](https://github.com/owlcms/owlcms4/blob/master/LICENSE.txt) for details.)  You may charge for your services and expertise, but everyone is entitled to the original software and to your modifications for free.

### Authoring and Software Acknowledgments

The software is written and maintained by Jean-François Lamy, IWF International Technical Official Category 1 (Canada)

See the file [pom.xml](pom.xml) for the list of Open Source software used in the project.  In particular, this project relies heavily on the [Vaadin](https://vaadin.com) application framework.
