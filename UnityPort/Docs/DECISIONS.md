# Decisiones técnicas iniciales

- Motor de reglas independiente de MonoBehaviour y de la capa visual.
- Estado serializable para guardado, replay y sincronización.
- Aleatoriedad con semilla explícita para reproducir partidas y depurar divergencias.
- UI, animaciones y red no pueden cambiar directamente el estado del dominio.
- La autoridad online deberá validar acciones y producir transiciones; los clientes sólo presentan estado confirmado.
- El renderer 3D consume datos de casillas, sin ser dueño de las reglas.
- URP con niveles de calidad por dispositivo; efectos de clima/postprocesado con degradación configurable.
- No fijar proveedor online definitivo hasta diseñar compatibilidad entre escritorio, WebGL, Android y consolas.
