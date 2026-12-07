/**
 * BoardOverlayModal.tsx
 * Modal de configuración de superposición de la lámina original del tablero
 * (Edición Original de Commonspoly - ZEMOS98 / Print-and-Play).
 *
 * Permite activar/desactivar la lámina sobre la mesa 3D y 2D,
 * graduar la opacidad, micro-ajustar rotación/escala y cargar escaneos propios.
 */

import React, { useRef, useState } from 'react';
import {
  Check,
  Eye,
  EyeOff,
  Image as ImageIcon,
  Layers,
  Maximize2,
  RefreshCw,
  RotateCw,
  Sliders,
  Upload,
  X
} from 'lucide-react';
import {
  BoardOverlaySettings,
  readFileAsDataUrl,
  resetBoardOverlayToOfficial,
  saveBoardOverlaySettings
} from '../../utils/boardOverlay';
import { playSound } from '../../utils/audio';
import { ModalFrame } from '../ui/MotionPrimitives';

interface BoardOverlayModalProps {
  isOpen: boolean;
  settings: BoardOverlaySettings;
  onUpdateSettings: (next: BoardOverlaySettings) => void;
  onClose: () => void;
}

export const BoardOverlayModal: React.FC<BoardOverlayModalProps> = ({
  isOpen,
  settings,
  onUpdateSettings,
  onClose
}) => {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [isDragging, setIsDragging] = useState(false);
  const [uploadError, setUploadError] = useState<string | null>(null);

  if (!isOpen) return null;

  const handleToggle = () => {
    playSound.uiClick();
    const next: BoardOverlaySettings = {
      ...settings,
      enabled: !settings.enabled
    };
    onUpdateSettings(next);
    saveBoardOverlaySettings(next);
  };

  const handleOpacityChange = (val: number) => {
    const next: BoardOverlaySettings = {
      ...settings,
      opacity: Math.max(0, Math.min(1, val))
    };
    onUpdateSettings(next);
    saveBoardOverlaySettings(next);
  };

  const handleScaleChange = (val: number) => {
    const next: BoardOverlaySettings = {
      ...settings,
      scale: Math.max(0.85, Math.min(1.15, val))
    };
    onUpdateSettings(next);
    saveBoardOverlaySettings(next);
  };

  const handleRotate = () => {
    playSound.uiClick();
    const rotations = [0, 90, 180, 270];
    const currentIdx = rotations.indexOf(settings.rotationZ);
    const nextIdx = (currentIdx + 1) % rotations.length;
    const next: BoardOverlaySettings = {
      ...settings,
      rotationZ: rotations[nextIdx]
    };
    onUpdateSettings(next);
    saveBoardOverlaySettings(next);
  };

  const handleResetToOfficial = () => {
    playSound.uiClick();
    const reset = resetBoardOverlayToOfficial();
    onUpdateSettings(reset);
    setUploadError(null);
  };

  const handleFileSelected = async (file: File) => {
    setUploadError(null);
    if (!file.type.startsWith('image/')) {
      setUploadError('Por favor selecciona un archivo de imagen válido (PNG, JPG, WebP).');
      return;
    }
    if (file.size > 15 * 1024 * 1024) {
      setUploadError('La imagen supera los 15 MB. Selecciona una versión más ligera.');
      return;
    }
    try {
      const dataUrl = await readFileAsDataUrl(file);
      const next: BoardOverlaySettings = {
        ...settings,
        enabled: true,
        imageUrl: dataUrl,
        isCustomUpload: true
      };
      onUpdateSettings(next);
      saveBoardOverlaySettings(next);
      playSound.uiClick();
    } catch {
      setUploadError('No se pudo procesar la imagen seleccionada.');
    }
  };

  const handleDrop = (e: React.DragEvent) => {
    e.preventDefault();
    setIsDragging(false);
    if (e.dataTransfer.files && e.dataTransfer.files.length > 0) {
      void handleFileSelected(e.dataTransfer.files[0]);
    }
  };

  return (
    <ModalFrame
      isOpen={isOpen}
      onBackdropClick={onClose}
      onEscape={onClose}
      ariaLabel="Superposición del Tablero Original"
      className="relative w-full max-w-2xl bg-slate-900 border border-teal-500/40 rounded-2xl shadow-2xl overflow-hidden flex flex-col max-h-[90vh] text-slate-100"
    >
      {/* Cabecera */}
      <div className="px-6 py-4 border-b border-slate-800 bg-slate-950/60 flex items-center justify-between shrink-0">
        <div className="flex items-center gap-3">
          <div className="w-10 h-10 rounded-xl bg-teal-500/20 border border-teal-500/40 flex items-center justify-center text-teal-300">
            <Layers className="w-5 h-5" />
          </div>
          <div>
            <h3 className="text-base font-bold text-white flex items-center gap-2">
              Superposición del Tablero Original
              <span className="text-[10px] uppercase font-semibold px-2 py-0.5 rounded-full bg-teal-950 text-teal-300 border border-teal-700/60">
                PDF / Print-and-Play
              </span>
            </h3>
            <p className="text-xs text-slate-400">
              Proyecta la lámina gráfica oficial de Commonspoly Edición Original (ZEMOS98) sobre el tablero.
            </p>
          </div>
        </div>

        <button
          type="button"
          onClick={onClose}
          aria-label="Cerrar modal"
          className="w-8 h-8 rounded-lg bg-slate-800/80 hover:bg-slate-700 text-slate-400 hover:text-white flex items-center justify-center transition-colors"
        >
          <X className="w-4 h-4" />
        </button>
      </div>

      {/* Cuerpo scrolleable */}
      <div className="p-6 space-y-6 overflow-y-auto text-sm leading-relaxed flex-1">
        {/* Switch Principal */}
        <div className="flex items-center justify-between p-4 rounded-xl bg-slate-950/70 border border-slate-800">
          <div className="flex items-center gap-3">
            <div
              className={`w-9 h-9 rounded-lg flex items-center justify-center transition-colors ${
                settings.enabled
                  ? 'bg-teal-500/20 text-teal-300 border border-teal-500/50'
                  : 'bg-slate-800 text-slate-400 border border-slate-700'
              }`}
            >
              {settings.enabled ? <Eye className="w-5 h-5" /> : <EyeOff className="w-5 h-5" />}
            </div>
            <div>
              <div className="font-bold text-white">Visualizar Lámina Original</div>
              <div className="text-xs text-slate-400">
                Superpone las ilustraciones oficiales sobre la mesa bajo las casillas 3D, fichas, dados y peones interactivos.
              </div>
            </div>
          </div>

          <button
            type="button"
            role="switch"
            aria-checked={settings.enabled}
            onClick={handleToggle}
            className={`w-13 h-7 rounded-full p-1 transition-colors flex items-center ${
              settings.enabled ? 'bg-teal-600 justify-end' : 'bg-slate-700 justify-start'
            }`}
          >
            <span className="w-5 h-5 rounded-full bg-white shadow-md block" />
          </button>
        </div>

        {/* Tarjeta de Vista Previa y Origen */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div className="sm:col-span-1 aspect-square rounded-xl overflow-hidden border border-slate-700 bg-slate-950 flex items-center justify-center relative shadow-inner">
            <img
              src={settings.imageUrl}
              alt="Lámina de tablero"
              referrerPolicy="no-referrer"
              className="w-full h-full object-cover"
              style={{
                transform: `rotate(${settings.rotationZ}deg) scale(${settings.scale})`
              }}
            />
            <div className="absolute bottom-1.5 inset-x-1.5 px-2 py-1 rounded bg-slate-950/85 backdrop-blur-sm text-[10px] text-center font-semibold text-slate-300 border border-slate-800 truncate">
              {settings.isCustomUpload ? 'Archivo Personalizado' : 'Lámina Canónica ZEMOS98'}
            </div>
          </div>

          <div className="sm:col-span-2 space-y-4 flex flex-col justify-between">
            {/* Control de Opacidad */}
            <div className="space-y-2">
              <div className="flex items-center justify-between text-xs font-semibold">
                <span className="text-slate-300 flex items-center gap-1.5">
                  <Sliders className="w-3.5 h-3.5 text-teal-400" />
                  Nivel de Opacidad de la Lámina
                </span>
                <span className="font-mono text-teal-300">{Math.round(settings.opacity * 100)}%</span>
              </div>
              <input
                type="range"
                min="0"
                max="100"
                step="2"
                value={Math.round(settings.opacity * 100)}
                onChange={e => handleOpacityChange(Number(e.target.value) / 100)}
                className="w-full accent-teal-500 cursor-pointer h-2 bg-slate-800 rounded-lg"
              />
              <div className="flex items-center gap-1.5 pt-1">
                {[25, 50, 75, 85, 100].map(pct => (
                  <button
                    key={pct}
                    type="button"
                    onClick={() => handleOpacityChange(pct / 100)}
                    className={`px-2 py-1 rounded text-[11px] font-semibold border transition-colors ${
                      Math.round(settings.opacity * 100) === pct
                        ? 'bg-teal-500/30 text-teal-200 border-teal-500'
                        : 'bg-slate-800/80 text-slate-400 border-slate-700 hover:text-white'
                    }`}
                  >
                    {pct}%
                  </button>
                ))}
              </div>
            </div>

            {/* Ajustes de Orientación y Escala */}
            <div className="grid grid-cols-2 gap-2 pt-1">
              <button
                type="button"
                onClick={handleRotate}
                className="min-h-[44px] px-3 py-2 rounded-xl bg-slate-800 hover:bg-slate-700 border border-slate-700 text-xs font-semibold text-slate-200 flex items-center justify-center gap-2 transition-colors"
              >
                <RotateCw className="w-4 h-4 text-teal-400" />
                <span>Girar ({settings.rotationZ}°)</span>
              </button>

              <div className="flex items-center gap-1 bg-slate-800/80 border border-slate-700 rounded-xl px-2.5 py-1.5">
                <Maximize2 className="w-3.5 h-3.5 text-slate-400 shrink-0" />
                <div className="flex-1 min-w-0">
                  <div className="text-[10px] text-slate-400 truncate">Escala: {Math.round(settings.scale * 100)}%</div>
                  <input
                    type="range"
                    min="85"
                    max="115"
                    step="1"
                    value={Math.round(settings.scale * 100)}
                    onChange={e => handleScaleChange(Number(e.target.value) / 100)}
                    className="w-full accent-teal-500 cursor-pointer h-1 bg-slate-700 rounded"
                  />
                </div>
              </div>
            </div>
          </div>
        </div>

        {/* Zona de Carga de Imagen Personalizada */}
        <div className="space-y-2">
          <div className="text-xs font-semibold text-slate-300 flex items-center justify-between">
            <span className="flex items-center gap-1.5">
              <Upload className="w-3.5 h-3.5 text-teal-400" />
              Cargar Imagen o Escaneo Propio (PDF / JPG / PNG)
            </span>
            {settings.isCustomUpload && (
              <button
                type="button"
                onClick={handleResetToOfficial}
                className="text-[11px] text-teal-400 hover:underline flex items-center gap-1"
              >
                <RefreshCw className="w-3 h-3" />
                Volver a Lámina Oficial ZEMOS98
              </button>
            )}
          </div>

          <div
            onDragOver={e => {
              e.preventDefault();
              setIsDragging(true);
            }}
            onDragLeave={() => setIsDragging(false)}
            onDrop={handleDrop}
            onClick={() => fileInputRef.current?.click()}
            className={`border-2 border-dashed rounded-xl p-4 text-center cursor-pointer transition-colors ${
              isDragging
                ? 'border-teal-400 bg-teal-950/30'
                : 'border-slate-700 bg-slate-950/40 hover:border-teal-500/60 hover:bg-slate-950/70'
            }`}
          >
            <input
              ref={fileInputRef}
              type="file"
              accept="image/png,image/jpeg,image/webp,image/svg+xml"
              className="hidden"
              onChange={e => {
                if (e.target.files && e.target.files.length > 0) {
                  void handleFileSelected(e.target.files[0]);
                }
              }}
            />
            <div className="flex flex-col items-center justify-center gap-1.5 text-slate-400">
              <ImageIcon className="w-6 h-6 text-teal-400" />
              <div className="text-xs">
                <span className="font-semibold text-teal-300">Haz clic para buscar</span> o arrastra tu archivo aquí
              </div>
              <div className="text-[10px] text-slate-500">
                Admite PNG, JPG o WebP de hasta 15 MB (extrae la página del tablero de tu PDF oficial).
              </div>
            </div>
          </div>

          {uploadError && (
            <div className="text-xs text-rose-400 bg-rose-950/40 border border-rose-800/50 rounded-lg p-2">
              {uploadError}
            </div>
          )}
        </div>
      </div>

      {/* Pie de modal */}
      <div className="px-6 py-3.5 border-t border-slate-800 bg-slate-950/80 flex items-center justify-between shrink-0">
        <button
          type="button"
          onClick={handleResetToOfficial}
          className="min-h-[44px] px-3 py-2 text-xs text-slate-400 hover:text-white flex items-center gap-1.5 transition-colors"
        >
          <RefreshCw className="w-3.5 h-3.5" />
          <span>Restablecer lámina canónica</span>
        </button>

        <button
          type="button"
          onClick={onClose}
          className="min-h-[44px] px-5 py-2 rounded-xl bg-teal-600 hover:bg-teal-500 text-white font-bold text-xs flex items-center gap-1.5 shadow-lg transition-colors"
        >
          <Check className="w-4 h-4" />
          <span>Listo</span>
        </button>
      </div>
    </ModalFrame>
  );
};
