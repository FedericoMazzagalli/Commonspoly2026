# Targets y perfiles de calidad

| Target | Perfil previsto | Consideraciones |
|---|---|---|
| Windows x64 | High | URP, teclado/ratón y mando |
| Linux x86_64 | High/Medium | Validar Vulkan/OpenGL según hardware |
| Steam Deck | Medium/High | Gamepad-first, 1280×800, suspensión/reanudación |
| WebGL (itch.io) | Low/Medium | Memoria acotada, sin asumir threads ni sockets nativos |
| Android | Low/Medium | URP mobile, controles táctiles, gestión térmica |
| Nintendo Switch | Medium | SDK y aprobación de Nintendo requeridos |
| PlayStation 5 | High | SDK/kits y certificación Sony requeridos |
| Xbox Series X/S | High | GDK, cuenta de desarrollador y certificación Microsoft requeridos |

Los perfiles son objetivos de diseño, no resultados de benchmark. Se fijarán presupuestos de CPU/GPU/memoria y resolución tras el primer prototipo medible.

## Comandos de compilación Unity 6.3

CommonspolyBuildCommand ofrece comandos abiertos:
- Windows 64-bit: win64, salida Builds/Windows64/Commonspoly.exe.
- Linux 64-bit y Steam Deck: linux64, salida Builds/Linux64/Commonspoly.x86_64.
- WebGL: webgl, salida en Builds/WebGL.
- Android: android, APK ARM64.

El perfil prototype genera/compila la escena local. El perfil online genera/compila el vestíbulo y exige Firebase Unity SDK, configuración Firebase y COMMONSPOLY_FIREBASE_UNITY. Cada proceso batch debe iniciarse con el argumento -buildTarget coincidente; el script no cambia la plataforma dentro de la misma sesión.

Unity Build Support debe estar instalado para cada target. Windows/Linux usan IL2CPP; Android usa ARM64, IL2CPP, API mínima 26 y target API automático; WebGL usa Brotli y fallback de descompresión. Son opciones iniciales, no benchmarks. Consolas requieren acceso de desarrollador, SDK y certificación.