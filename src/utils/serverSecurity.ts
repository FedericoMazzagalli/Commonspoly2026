import type { NextFunction, Request, Response } from 'express';

export const SECURITY_HEADERS: Record<string, string> = {
  'Cross-Origin-Opener-Policy': 'same-origin-allow-popups',
  'X-Content-Type-Options': 'nosniff',
  'Referrer-Policy': 'strict-origin-when-cross-origin',
  'Permissions-Policy': 'camera=(), microphone=(), geolocation=()'
};

export function applySecurityHeaders(_req: Request, res: Response, next: NextFunction): void {
  for (const [headerName, headerValue] of Object.entries(SECURITY_HEADERS)) {
    res.setHeader(headerName, headerValue);
  }
  next();
}

export interface SlidingWindowRateLimiterOptions {
  windowMs: number;
  maxRequests: number;
  maxTrackedKeys?: number;
  keyFn?: (req: Request) => string;
}

export interface RateLimitCheckResult {
  allowed: boolean;
  remaining: number;
  retryAfterSeconds: number;
}

export interface SlidingWindowRateLimiter {
  check: (key: string, nowMs?: number) => RateLimitCheckResult;
  middleware: (req: Request, res: Response, next: NextFunction) => void;
  reset: () => void;
}

export function createSlidingWindowRateLimiter(
  options: SlidingWindowRateLimiterOptions
): SlidingWindowRateLimiter {
  const windowMs = Math.max(1000, options.windowMs);
  const maxRequests = Math.max(1, options.maxRequests);
  const maxTrackedKeys = Math.max(64, options.maxTrackedKeys ?? 2000);
  const hitsByKey = new Map<string, number[]>();

  const pruneExpired = (nowMs: number) => {
    const cutoff = nowMs - windowMs;
    for (const [key, timestamps] of hitsByKey.entries()) {
      const fresh = timestamps.filter(ts => ts > cutoff);
      if (fresh.length === 0) {
        hitsByKey.delete(key);
      } else if (fresh.length !== timestamps.length) {
        hitsByKey.set(key, fresh);
      }
    }
  };

  const check = (key: string, nowMs = Date.now()): RateLimitCheckResult => {
    const normalizedKey = key || 'unknown';
    const cutoff = nowMs - windowMs;
    const existing = hitsByKey.get(normalizedKey) ?? [];
    const recent = existing.filter(ts => ts > cutoff);

    if (recent.length >= maxRequests) {
      hitsByKey.set(normalizedKey, recent);
      const oldest = recent[0] ?? nowMs;
      const retryAfterMs = Math.max(1000, oldest + windowMs - nowMs);
      return {
        allowed: false,
        remaining: 0,
        retryAfterSeconds: Math.ceil(retryAfterMs / 1000)
      };
    }

    if (!hitsByKey.has(normalizedKey) && hitsByKey.size >= maxTrackedKeys) {
      pruneExpired(nowMs);
      if (hitsByKey.size >= maxTrackedKeys) {
        const firstKey = hitsByKey.keys().next().value;
        if (firstKey !== undefined) {
          hitsByKey.delete(firstKey);
        }
      }
    }

    recent.push(nowMs);
    hitsByKey.set(normalizedKey, recent);
    return {
      allowed: true,
      remaining: Math.max(0, maxRequests - recent.length),
      retryAfterSeconds: 0
    };
  };

  const middleware = (req: Request, res: Response, next: NextFunction): void => {
    const clientKey = options.keyFn
      ? options.keyFn(req)
      : req.ip || req.socket?.remoteAddress || 'unknown';
    const result = check(clientKey);
    if (!result.allowed) {
      res.setHeader('Retry-After', String(result.retryAfterSeconds));
      res.status(429).json({
        error: 'Rate limit exceeded for this endpoint. Please retry shortly.',
        retryAfterSeconds: result.retryAfterSeconds
      });
      return;
    }
    next();
  };

  const reset = (): void => {
    hitsByKey.clear();
  };

  return { check, middleware, reset };
}
