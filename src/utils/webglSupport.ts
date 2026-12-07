/**
 * webglSupport.ts
 * Detección segura de disponibilidad de WebGL2 / WebGL1 antes de inicializar escenas Three.js.
 */

export function isWebGLAvailable(): boolean {
  if (typeof window === 'undefined' || typeof document === 'undefined') {
    return false;
  }

  try {
    const canvas = document.createElement('canvas');
    if (!canvas || typeof canvas.getContext !== 'function') {
      return false;
    }

    const gl2 = canvas.getContext('webgl2');
    if (gl2) {
      if (typeof gl2.getExtension === 'function') {
        gl2.getExtension('WEBGL_lose_context')?.loseContext();
      }
      return true;
    }

    const gl = canvas.getContext('webgl') || canvas.getContext('experimental-webgl');
    if (gl) {
      if ('getExtension' in gl && typeof (gl as WebGLRenderingContext).getExtension === 'function') {
        (gl as WebGLRenderingContext).getExtension('WEBGL_lose_context')?.loseContext();
      }
      return true;
    }

    return false;
  } catch {
    return false;
  }
}
