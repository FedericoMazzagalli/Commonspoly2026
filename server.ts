import process from "node:process";
import 'dotenv/config';
import http from 'node:http';
import express from 'express';
import type { Request, Response } from 'express';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { GoogleGenAI, ThinkingLevel, Type } from '@google/genai';

import {
  buildMeteorologicalPromptPayload,
  buildMeteorologicalSystemInstruction,
  normalizeInsightRiskLevel,
  validateMeteorologicalInsightBody
} from './src/utils/meteorologicalInsightApi.ts';
import {
  applySecurityHeaders,
  createSlidingWindowRateLimiter
} from './src/utils/serverSecurity.ts';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

const PORT = Number(process.env.PORT) || 3000;
const MODEL_NAME = 'gemini-4-hydrogen';

function getGenAIClient(): GoogleGenAI | null {
  const apiKey = process.env.GEMINI_API_KEY?.trim();
  if (!apiKey || apiKey === 'MY_GEMINI_API_KEY') {
    return null;
  }
  return new GoogleGenAI({
    apiKey,
    httpOptions: {
      headers: {
        'User-Agent': 'aistudio-build'
      }
    }
  });
}

function sleep(ms: number): Promise<void> {
  return new Promise(resolve => setTimeout(resolve, ms));
}

function extractStatusCode(err: unknown): number {
  if (err && typeof err === 'object') {
    const maybe = err as { status?: number; statusCode?: number; code?: number };
    if (typeof maybe.status === 'number') return maybe.status;
    if (typeof maybe.statusCode === 'number') return maybe.statusCode;
    if (typeof maybe.code === 'number') return maybe.code;
  }
  return 500;
}

async function generateInsightWithRetry(
  ai: GoogleGenAI,
  prompt: string,
  systemInstruction: string
): Promise<string> {
  let lastError: unknown;
  const maxAttempts = 3;

  for (let attempt = 1; attempt <= maxAttempts; attempt++) {
    try {
      const response = await ai.models.generateContent({
        model: MODEL_NAME,
        contents: prompt,
        config: {
          systemInstruction,
          thinkingConfig: {
            thinkingLevel: ThinkingLevel.LOW
          },
          responseMimeType: 'application/json',
          responseSchema: {
            type: Type.OBJECT,
            properties: {
              headline: {
                type: Type.STRING,
                description: 'Brief tactical headline (max 12 words) summarizing climate & strategy in target language.'
              },
              riskLevel: {
                type: Type.STRING,
                description: 'Canonical token: FAVORABLE, CAUTION, or CRITICAL.'
              },
              forecastSummary: {
                type: Type.STRING,
                description: '2-3 sentence analysis of how the 3-turn forecast impacts card success odds and climate.'
              },
              prioritizedResources: {
                type: Type.ARRAY,
                description: '2 to 3 concrete board resources or sectors to prioritize now.',
                items: {
                  type: Type.OBJECT,
                  properties: {
                    target: {
                      type: Type.STRING,
                      description: 'Resource tile or category name in target language.'
                    },
                    action: {
                      type: Type.STRING,
                      description: 'Recommended action in target language (Communize, Protect, Unlock).'
                    },
                    reason: {
                      type: Type.STRING,
                      description: 'Brief justification tied to weather and recent turn history.'
                    }
                  }
                }
              },
              neighborhoodAdvice: {
                type: Type.STRING,
                description: 'Specific advice about in-situ Neighborhood Decisions or cooperative positioning.'
              },
              nextTurnAction: {
                type: Type.STRING,
                description: 'Immediate 1-sentence suggested action for the active player.'
              }
            }
          }
        }
      });

      const text = response.text;
      if (!text) {
        throw new Error('Gemini returned an empty response.');
      }
      return text;
    } catch (err) {
      lastError = err;
      const status = extractStatusCode(err);
      const isRetryable = status === 429 || status >= 500;
      if (!isRetryable || attempt === maxAttempts) {
        throw err;
      }
      await sleep(350 * Math.pow(2, attempt - 1));
    }
  }

  throw lastError;
}

async function startServer() {
  const app = express();
  const httpServer = http.createServer(app);
  app.disable('x-powered-by');
  app.use(applySecurityHeaders);
  app.use(express.json({ limit: '1mb' }));

  const insightRateLimiter = createSlidingWindowRateLimiter({
    windowMs: 60_000,
    maxRequests: 20
  });

  app.get('/api/health', (_req: Request, res: Response) => {
    res.status(200).json({
      status: 'ok',
      timestamp: new Date().toISOString()
    });
  });

  app.post(
    '/api/meteorological-insight',
    insightRateLimiter.middleware,
    async (req: Request, res: Response) => {
    const validation = validateMeteorologicalInsightBody(req.body);
    if (!validation.ok) {
      res.status(400).json({ error: validation.error });
      return;
    }

    const ai = getGenAIClient();
    if (!ai) {
      res.status(503).json({
        error:
          'GEMINI_API_KEY is not configured on the server. Configure your key in Settings > Secrets to enable Meteorological Insight.'
      });
      return;
    }

    const { body } = validation;
    const systemInstruction = buildMeteorologicalSystemInstruction(
      body.language,
      body.languageName
    );
    const prompt = buildMeteorologicalPromptPayload(body);

    try {
      const rawJson = await generateInsightWithRetry(ai, prompt, systemInstruction);
      const parsed = JSON.parse(rawJson) as Record<string, unknown>;
      parsed.riskLevel = normalizeInsightRiskLevel(parsed.riskLevel);
      res.json({
        insight: parsed,
        model: MODEL_NAME,
        generatedAt: new Date().toISOString()
      });
    } catch (err) {
      const status = extractStatusCode(err);
      const message =
        err instanceof Error ? err.message : 'Unexpected error querying Gemini.';

      if (status === 400 || status === 403) {
        res.status(status).json({
          error:
            'Gemini API key is invalid or lacks permissions. Verify GEMINI_API_KEY in Settings > Secrets.',
          details: message
        });
        return;
      }

      if (status === 429) {
        res.status(429).json({
          error:
            'Rate limit reached querying Gemini. Retry in a few seconds or check quota in Settings > Secrets.',
          details: message
        });
        return;
      }

      res.status(502).json({
        error: 'Could not complete meteorological insight with Gemini.',
        details: message
      });
    }
  });

  if (process.env.NODE_ENV === 'production') {
    const distPath = path.resolve(__dirname, 'dist');
    app.use(
      '/assets',
      express.static(path.join(distPath, 'assets'), {
        maxAge: '365d',
        immutable: true
      })
    );
    app.use(express.static(distPath));
    app.get('*', (_req: Request, res: Response) => {
      res.sendFile(path.join(distPath, 'index.html'));
    });
  } else {
    const { createServer: createViteServer } = await import('vite');
    const hmrDisabled = process.env.DISABLE_HMR === 'true';
    const vite = await createViteServer({
      server: {
        middlewareMode: true,
        allowedHosts: true,
        hmr: hmrDisabled ? false : { server: httpServer },
        ws: { server: httpServer }
      },
      appType: 'spa'
    });
    app.use(vite.middlewares);
  }

  let isShuttingDown = false;
  const shutdown = (signal: string) => {
    if (isShuttingDown) return;
    isShuttingDown = true;
    console.log(`Received ${signal}, shutting down Commonspoly server cleanly...`);
    const forceExitTimer = setTimeout(() => {
      process.exit(1);
    }, 5000);
    forceExitTimer.unref();
    httpServer.close(() => {
      clearTimeout(forceExitTimer);
      process.exit(0);
    });
  };

  process.on('SIGTERM', () => shutdown('SIGTERM'));
  process.on('SIGINT', () => shutdown('SIGINT'));

  httpServer.listen(PORT, '0.0.0.0', () => {
    console.log(`Commonspoly server running on http://0.0.0.0:${PORT}`);
  });
}

startServer().catch(err => {
  console.error('Failed to start Commonspoly server:', err);
  process.exit(1);
});
