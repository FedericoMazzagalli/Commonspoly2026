import { useCallback, useEffect, useRef, useState } from 'react';
import { registerSW } from 'virtual:pwa-register';

export interface PWAUpdateState {
  needRefresh: boolean;
  offlineReady: boolean;
  isUpdating: boolean;
  applyUpdate: () => Promise<void>;
  dismissUpdate: () => void;
}

export function usePWAUpdate(): PWAUpdateState {
  const [needRefresh, setNeedRefresh] = useState(false);
  const [offlineReady, setOfflineReady] = useState(false);
  const [isUpdating, setIsUpdating] = useState(false);
  const updateSWRef = useRef<((reloadPage?: boolean) => Promise<void>) | null>(null);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    if (typeof window === 'undefined') {
      return () => {
        mountedRef.current = false;
      };
    }

    try {
      updateSWRef.current = registerSW({
        immediate: false,
        onNeedRefresh() {
          if (mountedRef.current) {
            setNeedRefresh(true);
          }
        },
        onOfflineReady() {
          if (mountedRef.current) {
            setOfflineReady(true);
          }
        }
      });
    } catch {
      // Ignorar si el navegador o entorno restringido bloquea Service Workers
    }

    return () => {
      mountedRef.current = false;
    };
  }, []);

  const applyUpdate = useCallback(async () => {
    if (!updateSWRef.current) return;
    setIsUpdating(true);
    try {
      await updateSWRef.current(true);
    } finally {
      if (mountedRef.current) {
        setIsUpdating(false);
      }
    }
  }, []);

  const dismissUpdate = useCallback(() => {
    setNeedRefresh(false);
    setOfflineReady(false);
  }, []);

  return {
    needRefresh,
    offlineReady,
    isUpdating,
    applyUpdate,
    dismissUpdate
  };
}
