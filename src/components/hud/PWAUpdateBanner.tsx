import React from 'react';
import { CheckCircle2, RefreshCw, X } from 'lucide-react';
import { usePWAUpdate } from '../../hooks/usePWAUpdate';
import { useI18n } from '../../i18n';

export interface PWAUpdateBannerProps {
  needRefresh?: boolean;
  offlineReady?: boolean;
  isUpdating?: boolean;
  onApplyUpdate?: () => void;
  onDismiss?: () => void;
}

export const PWAUpdateBanner: React.FC<PWAUpdateBannerProps> = ({
  needRefresh: controlledNeedRefresh,
  offlineReady: controlledOfflineReady,
  isUpdating: controlledIsUpdating,
  onApplyUpdate,
  onDismiss
}) => {
  const { t } = useI18n();
  const pwa = usePWAUpdate();

  const needRefresh = controlledNeedRefresh ?? pwa.needRefresh;
  const offlineReady = controlledOfflineReady ?? pwa.offlineReady;
  const isUpdating = controlledIsUpdating ?? pwa.isUpdating;
  const handleApply = onApplyUpdate ?? (() => void pwa.applyUpdate());
  const handleDismiss = onDismiss ?? pwa.dismissUpdate;

  if (!needRefresh && !offlineReady) {
    return null;
  }

  return (
    <div
      role="status"
      aria-live="polite"
      data-testid="pwa-update-banner"
      className="fixed bottom-4 end-4 z-[85] max-w-sm rounded-2xl bg-slate-900/95 border border-teal-500/60 shadow-2xl backdrop-blur-md p-3.5 text-slate-100 pointer-events-auto"
    >
      <div className="flex items-start gap-3">
        <div
          className={`p-2 rounded-xl shrink-0 ${
            needRefresh
              ? 'bg-teal-500/20 text-teal-300 border border-teal-500/40'
              : 'bg-emerald-500/20 text-emerald-300 border border-emerald-500/40'
          }`}
        >
          {needRefresh ? (
            <RefreshCw className={`w-4 h-4 ${isUpdating ? 'animate-spin' : ''}`} />
          ) : (
            <CheckCircle2 className="w-4 h-4" />
          )}
        </div>

        <div className="min-w-0 flex-1 space-y-2">
          {needRefresh ? (
            <>
              <div>
                <div className="text-xs font-extrabold text-white">
                  {t.pwa.updateAvailableTitle}
                </div>
                <p className="text-[11px] text-slate-300 mt-0.5 leading-relaxed">
                  {t.pwa.updateAvailableDesc}
                </p>
              </div>
              <button
                type="button"
                data-testid="pwa-update-now-btn"
                disabled={isUpdating}
                onClick={handleApply}
                className="min-h-[44px] px-3.5 py-2 rounded-xl bg-teal-500 hover:bg-teal-400 disabled:opacity-60 text-slate-950 font-black text-xs inline-flex items-center gap-1.5 transition-colors"
              >
                <RefreshCw className={`w-3.5 h-3.5 ${isUpdating ? 'animate-spin' : ''}`} />
                <span>{t.pwa.updateNowBtn}</span>
              </button>
            </>
          ) : (
            <div className="text-xs font-bold text-emerald-100 pt-1">
              {t.pwa.offlineReadyMsg}
            </div>
          )}
        </div>

        <button
          type="button"
          data-testid="pwa-dismiss-btn"
          onClick={handleDismiss}
          aria-label={t.pwa.dismissUpdateAria}
          className="min-w-[44px] min-h-[44px] -mt-1 -me-1 flex items-center justify-center rounded-xl text-slate-400 hover:text-white hover:bg-slate-800 transition-colors shrink-0"
        >
          <X className="w-4 h-4" />
        </button>
      </div>
    </div>
  );
};
