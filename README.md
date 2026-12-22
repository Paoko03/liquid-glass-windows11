# Liquid Glass para Windows 11

Barra de tareas flotante, vidrio en menús y Explorador, esquinas redondeadas y barra que se oculta solo al maximizar.

## Instalar

1. **Code → Download ZIP** y descomprime la carpeta.
2. Doble clic en `Instalar.cmd`. Si Windows muestra una advertencia por ser un archivo descargado, elige *Más información → Ejecutar de todas formas*.
3. Acepta el permiso de administrador.
4. Cierra sesión y vuelve a entrar.

## Qué hace

- Instala [Windhawk](https://windhawk.net) con `winget` si no está (acepta sus condiciones de instalación por ti).
- Descarga el código oficial de 8 mods, comprueba que sea el mismo que se probó y lo compila en tu equipo.
- Guarda una copia de los ajustes de Windhawk anteriores y aplica los de `ajustes.json`. Si ya usabas esos mods, sus ajustes se reemplazan.
- Cambia: apps en modo claro, sistema en modo oscuro, transparencia activada y búsqueda como icono.
- Compila `AutoOcultar.exe` en `%USERPROFILE%\LiquidGlass` y lo deja en el Inicio.

## Requisitos

Windows 11 x64. Probado solo en la compilación 26300 (26H2); en otras versiones algún estilo puede verse distinto. Los equipos ARM no están soportados.

## Desinstalar

Doble clic en `Desinstalar.cmd`.

## Créditos

Los mods son de sus autores y se descargan desde el [catálogo de Windhawk](https://windhawk.net/mods); este repositorio solo trae ajustes e instalador.
