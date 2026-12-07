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
