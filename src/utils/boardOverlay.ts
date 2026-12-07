/**
 * boardOverlay.ts
 * Gestor de superposición gráfica del tablero original (lámina oficial de la
 * Edición Original de Commonspoly / ZEMOS98 incluida en el PDF de reglas e impresión).
 *
 * Permite superponer la ilustración original en el tablero 3D y 2D,
 * calibrar su opacidad, modo de fusión y cargar un escaneo o archivo propio.
 */

export type OverlayBlendMode = 'normal' | 'multiply' | 'screen' | 'overlay';

export interface BoardOverlaySettings {
  /** Indica si la superposición visual está activa */
  enabled: boolean;
  /** Nivel de opacidad (0.0 a 1.0) */
  opacity: number;
  /** Ruta o Data URL de la imagen del tablero */
  imageUrl: string;
  /** Modo de mezcla cromática */
  blendMode: OverlayBlendMode;
  /** Indica si es una imagen personalizada subida por el usuario */
  isCustomUpload: boolean;
  /** Rotación en el plano en grados (0, 90, 180, 270) */
  rotationZ: number;
  /** Escala relativa de alineación (0.85 a 1.15) */
  scale: number;
}

export const OFFICIAL_BOARD_IMAGE_URL = '/assets/commonspoly_original_v3_board.jpg';
export const BOARD_OVERLAY_STORAGE_KEY = 'commonspoly_board_overlay_v1';
export const BOARD_OVERLAY_EVENT_KEY = 'commonspoly_board_overlay_changed';

export const DEFAULT_BOARD_OVERLAY_SETTINGS: BoardOverlaySettings = {
  enabled: true,
  opacity: 0.82,
  imageUrl: OFFICIAL_BOARD_IMAGE_URL,
  blendMode: 'normal',
  isCustomUpload: false,
  rotationZ: 0,
  scale: 1.0
};

/**
 * Lee los ajustes de superposición guardados en localStorage o devuelve el valor por defecto.
 */
export function getStoredBoardOverlaySettings(): BoardOverlaySettings {
  if (typeof window === 'undefined') return DEFAULT_BOARD_OVERLAY_SETTINGS;
  try {
    const raw = localStorage.getItem(BOARD_OVERLAY_STORAGE_KEY);
    if (!raw) return DEFAULT_BOARD_OVERLAY_SETTINGS;
    const parsed = JSON.parse(raw) as Partial<BoardOverlaySettings>;
    const rawImageUrl =
      typeof parsed.imageUrl === 'string' && parsed.imageUrl.trim()
        ? parsed.imageUrl
        : OFFICIAL_BOARD_IMAGE_URL;
    const migratedImageUrl =
      rawImageUrl === '/assets/original_board_print.svg' ||
      rawImageUrl === '/assets/original_board_print.jpg'
        ? OFFICIAL_BOARD_IMAGE_URL
        : rawImageUrl;
    return {
      enabled: typeof parsed.enabled === 'boolean' ? parsed.enabled : true,
      opacity: typeof parsed.opacity === 'number' && Number.isFinite(parsed.opacity)
        ? Math.max(0, Math.min(1, parsed.opacity))
        : 0.82,
      imageUrl: migratedImageUrl,
      blendMode: parsed.blendMode && ['normal', 'multiply', 'screen', 'overlay'].includes(parsed.blendMode)
        ? parsed.blendMode
        : 'normal',
      isCustomUpload: Boolean(parsed.isCustomUpload),
      rotationZ: [0, 90, 180, 270].includes(parsed.rotationZ as number) ? (parsed.rotationZ as number) : 0,
      scale: typeof parsed.scale === 'number' && Number.isFinite(parsed.scale)
        ? Math.max(0.85, Math.min(1.15, parsed.scale))
        : 1.0
    };
  } catch {
    return DEFAULT_BOARD_OVERLAY_SETTINGS;
  }
}

/**
 * Guarda los ajustes en localStorage y emite un evento para actualizar la vista en tiempo real.
 */
export function saveBoardOverlaySettings(settings: BoardOverlaySettings): void {
  if (typeof window === 'undefined') return;
  try {
    localStorage.setItem(BOARD_OVERLAY_STORAGE_KEY, JSON.stringify(settings));
    window.dispatchEvent(new CustomEvent(BOARD_OVERLAY_EVENT_KEY, { detail: settings }));
  } catch (err) {
    console.warn('[boardOverlay] Error persistiendo ajustes de superposición:', err);
  }
}

/**
 * Restablece la configuración a la lámina oficial canónica del PDF de ZEMOS98.
 */
export function resetBoardOverlayToOfficial(): BoardOverlaySettings {
  const officialSettings: BoardOverlaySettings = {
    ...DEFAULT_BOARD_OVERLAY_SETTINGS,
    enabled: true,
    opacity: 0.82,
    imageUrl: OFFICIAL_BOARD_IMAGE_URL,
    isCustomUpload: false,
    rotationZ: 0,
    scale: 1.0
  };
  saveBoardOverlaySettings(officialSettings);
  return officialSettings;
}

/**
 * Convierte un archivo local (JPG, PNG, WebP) subido por el usuario a DataURL.
 */
export function readFileAsDataUrl(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === 'string') {
        resolve(reader.result);
      } else {
        reject(new Error('Formato de archivo no legible'));
      }
    };
    reader.onerror = () => reject(reader.error ?? new Error('Error al leer archivo'));
    reader.readAsDataURL(file);
  });
}
