# Botoneras USB 1–6 con OWLCMS en Docker Desktop

El locutor escribe con el teclado de Windows. Las botoneras USB de los jueces se asignan a WSL 2 y un segundo contenedor lee únicamente los dispositivos indicados. Este lector publica los votos en el broker MQTT de OWLCMS. El navegador del atleta puede quedar sin foco.

| Juez | Blanco | Rojo |
|---|---|---|
| 1 | 1 | 2 |
| 2 | 3 | 4 |
| 3 | 5 | 6 |

Se admiten la fila de números y el teclado numérico. Conserva las asignaciones originales. No ejecutes el programa de Windows para F13–F18 en este modo.

## Ensayar con el teclado del ordenador

Para ensayar en una sesión de prueba con tres árbitros, basta el contenedor principal actualizado. No hace falta conectar dispositivos ni arrancar el lector. **Los votos de este modo se guardan en la competición abierta.** Usa datos de ejemplo.

1. Abre [el locutor con el teclado de árbitros](http://localhost:8080/lifting/announcer?fop=A&refereeKeys=true) y [el tablero de decisiones del atleta](http://localhost:8080/displays/athleteFacingDecision?fop=A) en ventanas separadas. Comprueba que ambas usan la misma tarima. El título del locutor incluye el rol de árbitro cuando el modo está activado.
2. Selecciona una tanda con atletas pesados y comienza el levantamiento. Arranca el reloj. Haz clic en una zona libre del locutor, fuera de los campos de texto. Pulsa 1, 3 y 5 sucesivamente para comprobar los tres blancos. En el siguiente intento prueba 2, 4 y 6 para los tres rojos.
3. Mientras escribes en Apellido, las teclas deben introducir texto sin votar. La barra de direcciones pertenece al navegador y tampoco envía pulsaciones a OWLCMS. El modo requiere permisos para decidir y queda inactivo con árbitro único.
4. Antes de competir vuelve a la [URL normal del locutor](http://localhost:8080/lifting/announcer?fop=A), sin `refereeKeys=true`. Para votar mientras el locutor escribe, conecta las botoneras al lector independiente descrito a continuación.

## 1. Construir y arrancar OWLCMS

Desde PowerShell en la raíz del repositorio, con Docker Desktop en modo Linux y WSL 2, ejecuta el comando habitual. Este proyecto usa el JAR de distribución y el archivo de registro preparados previamente en `owlcms-docker/target/docker-context/`. La imagen compila el lector, sus pruebas y `AnnouncerContent.java` para incluir el modo de teclado. Los demás cambios a la aplicación principal requieren actualizar ese JAR.

```powershell
docker build --no-cache -t owlcms-pulsadores:asm-fix .
```

Para una prueba local con datos temporales, ejecuta lo siguiente.

```powershell
docker run -d --name owlcms -e OWLCMS_MEMORYMODE=true -p 127.0.0.1:8080:8080 -p 127.0.0.1:1883:1883 owlcms-pulsadores:asm-fix
docker logs -f owlcms
```

Espera a `OWLCMS Ready` y sal del seguimiento con Ctrl+C. Abre [OWLCMS](http://127.0.0.1:8080/). Para competición conserva el volumen, la base de datos, la autenticación y las demás opciones de tu despliegue. El modo en memoria pierde los datos al detenerse. Una imagen nueva no actualiza contenedores ya creados.

El broker integrado está habilitado con `OWLCMS_ENABLEEMBEDDEDMQTT=true`. MQTT TCP usa 1883. El proxy WebSocket atiende en `ws://127.0.0.1:8080/mqtt` y el puerto 9090 es interno. El lector comparte la red del servidor y no necesita publicar 1883 en el host si no hay otros clientes. Evita publicar un broker anónimo en la red. Configura las credenciales de MQTT de OWLCMS y proporciona al lanzador las variables `OWLCMS_MQTTUSERNAME` y `OWLCMS_MQTTPASSWORD` cuando corresponda. Si cambias el puerto **interno**, define también `OWLCMS_MQTTPORT` para el lector. Este modo requiere el broker interno, sin `OWLCMS_MQTTSERVER` externo.

## 2. Asignar solo las botoneras a WSL 2

Sigue la [guía de Microsoft para USB en WSL](https://learn.microsoft.com/windows/wsl/connect-usb) e instala una versión actual de usbipd-win si hace falta. Con Docker Desktop iniciado, identifica cada botonera por separado. Utiliza el BUSID de la botonera, nunca el del teclado del locutor, el ratón o el concentrador USB. El dispositivo conectado a WSL deja de enviar teclas a Windows mientras esté asignado.

```powershell
usbipd list
# Ejemplo para una botonera. Sustituye 4-2 por el BUSID real.
usbipd bind --busid 4-2
usbipd attach --wsl --busid 4-2
wsl.exe -d docker-desktop -- cat /proc/bus/input/devices
wsl.exe -d docker-desktop -- ls -l /dev/input
```

El paso `bind` requiere PowerShell como administrador la primera vez. Repite la conexión de una en una y anota el nuevo `eventN` que aparece en la línea `Handlers` de cada teclado. Si un dispositivo tiene varias interfaces, elige la que corresponde a las teclas. Si no aparece ningún `eventN`, revisa la conexión USB/IP y el soporte HID y evdev de WSL antes de seguir. Las rutas pueden cambiar al reiniciar o reconectar.

## 3. Iniciar el lector

En otra consola desde la raíz, indica el nombre del contenedor de OWLCMS, la tarima exacta y los números de evento **en orden de juez**. Para tres botoneras que aparecen como `event2`, `event3` y `event4`, por ejemplo, usa

```powershell
.\owlcms-docker\pulsadores.cmd owlcms A 2 3 4
```

Para un único dispositivo que agrupe las seis teclas en `event2`, usa en su lugar

```powershell
.\owlcms-docker\pulsadores.cmd owlcms A 2
```

Espera una línea `READY` por entrada. Con tres dispositivos, cada uno acepta solo su pareja de dígitos. El lector ignora las repeticiones automáticas y las liberaciones. Envía `1 good`, `1 bad`, `2 good`, `2 bad`, `3 good` o `3 bad` al tema `owlcms/refbox/decision/A` para la tarima A, sin retención ni reenvío de votos pendientes. Si se desconecta una botonera o el broker, comprueba los resultados, vuelve a verificar las rutas y arranca de nuevo el lector.

## 4. Comprobar y finalizar

Antes de competir, abre una sesión de prueba con tres jueces. Activa el sonido del tablero y arranca el reloj desde el locutor. Escribe `123456` en el filtro de apellidos y deja allí el cursor. Verifica que escribir no produzca votos. En el primer intento pulsa 1, 4 y 5 y comprueba blanco, rojo y blanco. En el siguiente pulsa 2, 3 y 6 y comprueba rojo, blanco y rojo. El texto y el foco del locutor deben mantenerse. El sonido sigue a cargo de la configuración de OWLCMS.

Al terminar, detén el lector con Ctrl+C. Para devolver cada botonera a Windows, sustituye el BUSID en `usbipd detach --busid 4-2`. Si ya no necesitas compartirla, usa `usbipd unbind --busid 4-2` como administrador.
