# Orbit 4.0.1 para Windows

Barra de tareas portátil con menú Inicio propio, agrupación por aplicación y medidores de rendimiento en cada monitor. Escrita en C# y WPF para Windows x64.

**[Probar la demo](https://macc961112.github.io/orbit-windows/)** · [Descargar Orbit 4.0.1 para Windows x64](https://macc961112.github.io/orbit-windows/Orbit-4.0.1-Windows-x64.zip) · [Guía de uso](src/LEEME.txt)

## Modo juego

Orbit se oculta en el monitor del juego activo o de la aplicación a pantalla completa. Vuelve al cambiar a otra ventana de escritorio. Ctrl + Alt + F10 activa o desactiva la ocultación manual de todas las barras de Orbit. La detección automática sigue activa al desactivar el modo manual.

## Primer uso

1. Extrae el ZIP en una carpeta donde puedas guardar archivos.
2. Abre `Orbit.exe`. El ejecutable es portátil y no está firmado digitalmente.
3. Pulsa **Windows** para abrir Inicio en la pantalla del puntero. Arrastra archivos o carpetas a la barra para anclarlos.

Orbit oculta las barras del sistema mientras se ejecuta. **Ctrl + Alt + F11** las vuelve a mostrar. Para cerrar la aplicación, abre la tuerca y elige **Salir y restaurar Windows**. Si la barra y el proceso auxiliar se cierran juntos, usa `Recuperar.cmd` desde la carpeta extraída.

| Control | Acción |
| --- | --- |
| Alt + Q | Buscar aplicaciones, ventanas y archivos recientes |
| Ctrl + Alt + Espacio | Abrir Inicio de Orbit |
| Clic en un icono con contador | Elegir entre las ventanas abiertas |
| Clic derecho sobre una aplicación | Gestionar el anclaje |
| Rueda sobre el altavoz | Ajustar el volumen |
| Esc | Cerrar el panel |

## Compatibilidad y datos locales

Probado en Windows 11 x64 con tres pantallas. Los datos de GPU, temperatura, consumo y VRAM dependen de la primera GPU NVIDIA disponible y del controlador NVML. La agrupación puede variar en aplicaciones alojadas en otros procesos. El tráfico suma interfaces activas y puede contar tráfico VPN dos veces.

Orbit utiliza un control global de teclado para distinguir la tecla Windows sola de sus combinaciones. No registra el texto escrito. Lee títulos de ventanas y accesos recientes para el buscador. Elegir la búsqueda web envía la consulta a Google en el navegador predeterminado.

Los favoritos y ajustes se guardan en texto local. No compartas `orbit.ini`, `orbit-settings.txt`, registros ni capturas de prueba. Evita guardar enlaces con credenciales.

## Compilar

Con .NET Framework 4.x de 64 bits disponible, abre una consola en `src` y ejecuta `build.cmd`. Se genera `Orbit.exe`. La prueba `Orbit.exe --test` comprueba la interfaz y genera archivos locales que pueden mostrar las aplicaciones abiertas.

La web estática se publica desde `docs` con GitHub Pages.

## Verificar el paquete

SHA-256 de `Orbit-4.0.1-Windows-x64.zip`

```text
6A4D3B81CC7ECD1002490FC23C83F1BC80FC11E045005D04BB14A757B52BAED1
```

Puedes compararlo usando `Get-FileHash .\Orbit-4.0.1-Windows-x64.zip` en PowerShell.

