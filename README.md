# Liquid Glass para Windows 11

Barra de tareas flotante, vidrio en menús, Explorador y Configuración, esquinas redondeadas y un botón para ocultar la barra.

## Instalar

1. **Code → Download ZIP** y descomprime la carpeta.
2. Doble clic en `Instalar.cmd`. Si Windows muestra una advertencia por ser un archivo descargado, elige *Más información → Ejecutar de todas formas*. Si no aparece esa opción, lee [Smart App Control](#smart-app-control).
3. Acepta el permiso de administrador.
4. Cierra sesión y vuelve a entrar.

## Actualizar

Descarga el ZIP de nuevo y ejecuta `Instalar.cmd` encima; no hace falta desinstalar. Reemplaza el programa de la barra y vuelve a aplicar los ajustes de `ajustes.json`. Si Windhawk pregunta si quieres reiniciar el Explorador, responde *Sí*.

## Qué hace

- Instala [Windhawk](https://windhawk.net) con `winget` si no está (acepta sus condiciones de instalación por ti).
- Descarga el código oficial de 9 mods, comprueba que sea el mismo que se probó y lo compila en tu equipo.
- Guarda una copia de los ajustes de Windhawk anteriores y aplica los de `ajustes.json`. Si ya usabas esos mods, sus ajustes se reemplazan.
- Agrega `dwm.exe` a la lista de inclusión de procesos de Windhawk, necesaria para las esquinas redondeadas.
- Cambia: apps en modo claro, sistema en modo oscuro, transparencia activada y búsqueda como icono.
- Compila `AutoOcultar.exe` en `%USERPROFILE%\LiquidGlass` y crea una tarea programada que lo abre al iniciar sesión.
- Deja en el escritorio el acceso directo *Ocultar barra* (Ctrl+Alt+H).

## La barra

Queda siempre visible y las apps maximizadas ocupan todo el alto de la pantalla, por detrás de ella. En los espacios vacíos entre sus secciones, los clics llegan a la app.

- **Ocultarla o mostrarla:** clic en el icono de la flecha, junto al reloj, o Ctrl+Alt+H. Oculta, se asoma al llevar el mouse al borde inferior.
- **Ocultamiento automático:** clic derecho en ese icono → *Ocultar sola al maximizar*. Viene apagado y se recuerda al reiniciar.

## Requisitos

Windows 11 x64. Probado solo en la compilación 26300 (26H2); en otras versiones algún estilo puede verse distinto. Los equipos ARM no están soportados.

Si ya tienes Windhawk 2.0, necesita sus herramientas de desarrollo (el compilador), que no se instalan por defecto.

### Smart App Control

Muchos equipos con Windows 11 lo traen activado. Bloquea los `.cmd` descargados y los programas sin firma, como los mods y `AutoOcultar.exe`, que se compilan en tu equipo. No permite excepciones por aplicación, así que con él activado esto no se puede instalar. El instalador lo detecta y se detiene sin cambiar nada.

Se desactiva en *Seguridad de Windows → Control de aplicaciones y navegador → Smart App Control*, pero eso reduce la protección de todo el equipo: decide si te compensa.

### Actualizaciones de Windows

Cuatro mods (altura de la barra, iconos de la bandeja, esquinas y Explorador) usan símbolos que publica Microsoft. Tras algunas actualizaciones tardan en estar disponibles y esos mods dejan de funcionar hasta entonces.

## Desinstalar

Doble clic en `Desinstalar.cmd` y acepta el permiso de administrador; si lo cancelas, se restauran tus ajustes de usuario pero los mods siguen activos.

Windhawk queda instalado, con `dwm.exe` en su lista de inclusión. Si ya usabas alguno de estos mods, al terminar se muestra la copia `.reg` con sus ajustes anteriores: ábrela para recuperarlos.

## Créditos

Los mods son de sus autores y se descargan desde el [catálogo de Windhawk](https://windhawk.net/mods); este repositorio solo trae ajustes e instalador.
