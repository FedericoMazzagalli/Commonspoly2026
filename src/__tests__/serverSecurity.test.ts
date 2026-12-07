// @vitest-environment node
import { describe, expect, it, vi } from 'vitest';
import type { NextFunction, Request, Response } from 'express';
import {
  SECURITY_HEADERS,
  applySecurityHeaders,
  createSlidingWindowRateLimiter
} from '../utils/serverSecurity';

describe('Express Server Security Headers & Sliding-Window Rate Limiter', () => {
  it('applies iframe-safe security headers while allowing Google Auth popups', () => {
    const headers = new Map<string, string>();
    const res = {
      setHeader: (name: string, val: string) => {
        headers.set(name.toLowerCase(), val);
      }
    } as unknown as Response;
    const next = vi.fn() as unknown as NextFunction;

    applySecurityHeaders({} as Request, res, next);

    expect(next).toHaveBeenCalledTimes(1);
    expect(headers.get('cross-origin-opener-policy')).toBe('same-origin-allow-popups');
    expect(headers.get('x-content-type-options')).toBe('nosniff');
    expect(headers.get('referrer-policy')).toBe('strict-origin-when-cross-origin');
    expect(headers.get('permissions-policy')).toBe(SECURITY_HEADERS['Permissions-Policy']);
    expect(headers.has('x-frame-options')).toBe(false);
  });

  it('enforces sliding-window rate limits per client key with Retry-After and resets after window expires', () => {
    const limiter = createSlidingWindowRateLimiter({
      windowMs: 10_000,
      maxRequests: 2
    });

    expect(limiter.check('10.0.0.1', 1_000)).toEqual({
      allowed: true,
      remaining: 1,
      retryAfterSeconds: 0
    });
    expect(limiter.check('10.0.0.1', 2_000)).toEqual({
      allowed: true,
      remaining: 0,
      retryAfterSeconds: 0
    });

    const blocked = limiter.check('10.0.0.1', 3_000);
    expect(blocked.allowed).toBe(false);
    expect(blocked.retryAfterSeconds).toBe(8);

    // Distinct client key remains unaffected
    expect(limiter.check('10.0.0.2', 3_000).allowed).toBe(true);

    // Once window expires beyond 1_000 + 10_000, client 10.0.0.1 is allowed again
    expect(limiter.check('10.0.0.1', 11_001).allowed).toBe(true);
  });

  it('middleware responds with 429 and Retry-After header when quota is exceeded', () => {
    const limiter = createSlidingWindowRateLimiter({
      windowMs: 60_000,
      maxRequests: 1
    });

    const makeRes = () => {
      const headers = new Map<string, string>();
      let statusCode = 200;
      let jsonBody: unknown;
      const res = {
        setHeader: (k: string, v: string) => headers.set(k.toLowerCase(), v),
        status: (code: number) => {
          statusCode = code;
          return res;
        },
        json: (body: unknown) => {
          jsonBody = body;
          return res;
        }
      } as unknown as Response;
      return {
        res,
        getStatus: () => statusCode,
        getHeaders: () => headers,
        getJson: () => jsonBody
      };
    };

    const req = { ip: '192.168.1.50' } as Request;
    const next1 = vi.fn() as unknown as NextFunction;
    const r1 = makeRes();
    limiter.middleware(req, r1.res, next1);
    expect(next1).toHaveBeenCalledTimes(1);

    const next2 = vi.fn() as unknown as NextFunction;
    const r2 = makeRes();
    limiter.middleware(req, r2.res, next2);
    expect(next2).not.toHaveBeenCalled();
    expect(r2.getStatus()).toBe(429);
    expect(Number(r2.getHeaders().get('retry-after'))).toBeGreaterThanOrEqual(1);
    expect((r2.getJson() as { retryAfterSeconds: number }).retryAfterSeconds).toBeGreaterThanOrEqual(1);
  });
});
