/**
 * leaderboard.ts
 * Servicio de Clasificación Global ('Leaderboard') para Commonspoly en Firestore (/leaderboard/{userId}).
 * Re-exporta los tipos y utilidades locales desde ./leaderboardLocal para compatibilidad.
 */

import {
  collection,
  doc,
  getDoc,
  getDocs,
  limit,
  onSnapshot,
  orderBy,
  query,
  serverTimestamp,
  setDoc,
  Timestamp,
  updateDoc,
  where,
  type Unsubscribe
} from 'firebase/firestore';
import { db, handleFirestoreError, OperationType, type User } from '../firebase';
import {
  clampLeaderboardInt,
  isRecordBetter,
  LEADERBOARD_COLLECTION,
  LeaderboardEntry,
  LeaderboardMatchSnapshot,
  loadSavedLeaderboardAlias,
  markLocalBestSynced,
  sanitizeCharacterId,
  sanitizeDisplayAlias,
  saveLocalBestRecordIfBetter,
  sortLeaderboardEntries
} from './leaderboardLocal';

export * from './leaderboardLocal';

function toMillis(ts: unknown): number | undefined {
  if (ts instanceof Timestamp) return ts.toMillis();
  if (ts && typeof ts === 'object' && 'toMillis' in ts && typeof (ts as { toMillis: () => number }).toMillis === 'function') {
    return (ts as { toMillis: () => number }).toMillis();
  }
  return undefined;
}

function docToLeaderboardEntry(id: string, data: Record<string, unknown>): LeaderboardEntry {
  return {
    uid: typeof data.uid === 'string' ? data.uid : id,
    displayAlias: sanitizeDisplayAlias(typeof data.displayAlias === 'string' ? data.displayAlias : undefined),
    leadCharacterId: sanitizeCharacterId(typeof data.leadCharacterId === 'string' ? data.leadCharacterId : undefined),
    efficiencyPct: clampLeaderboardInt(Number(data.efficiencyPct ?? 0), 0, 100),
    boardRecoveryPct: clampLeaderboardInt(Number(data.boardRecoveryPct ?? 0), 0, 100),
    teamSynergyPct: clampLeaderboardInt(Number(data.teamSynergyPct ?? 0), 0, 100),
    tierLabel: typeof data.tierLabel === 'string' ? data.tierLabel.slice(0, 48) : 'Transición Parcial',
    result:
      data.result === 'VICTORY' || data.result === 'DRAW' || data.result === 'DEFEAT'
        ? data.result
        : 'DRAW',
    round: clampLeaderboardInt(Number(data.round ?? 1), 1, 20),
    commonCount: clampLeaderboardInt(Number(data.commonCount ?? 0), 0, 40),
    totalResourceTiles: clampLeaderboardInt(Number(data.totalResourceTiles ?? 22), 1, 40),
    totalCooperativeActions: clampLeaderboardInt(Number(data.totalCooperativeActions ?? 0), 0, 9999),
    playersCount: clampLeaderboardInt(Number(data.playersCount ?? 4), 2, 8),
    teamSummary: typeof data.teamSummary === 'string' ? data.teamSummary.slice(0, 120) : 'Equipo Cooperativo',
    isPublic: true,
    createdAtMs: toMillis(data.createdAt),
    updatedAtMs: toMillis(data.updatedAt)
  };
}

function buildLeaderboardQuery(maxRows = 25) {
  return query(
    collection(db, LEADERBOARD_COLLECTION),
    where('efficiencyPct', '>=', 0),
    orderBy('efficiencyPct', 'desc'),
    limit(Math.min(50, Math.max(1, maxRows)))
  );
}

export async function fetchGlobalLeaderboardOnce(maxRows = 25): Promise<LeaderboardEntry[]> {
  try {
    const snap = await getDocs(buildLeaderboardQuery(maxRows));
    const entries = snap.docs.map(d => docToLeaderboardEntry(d.id, d.data() as Record<string, unknown>));
    return sortLeaderboardEntries(entries);
  } catch (error) {
    handleFirestoreError(error, OperationType.LIST, LEADERBOARD_COLLECTION);
  }
}

export function subscribeGlobalLeaderboard(
  onData: (entries: LeaderboardEntry[]) => void,
  onError?: (err: Error) => void,
  maxRows = 25
): Unsubscribe {
  const q = buildLeaderboardQuery(maxRows);
  return onSnapshot(
    q,
    snapshot => {
      const entries = snapshot.docs.map(d =>
        docToLeaderboardEntry(d.id, d.data() as Record<string, unknown>)
      );
      onData(sortLeaderboardEntries(entries));
    },
    error => {
      try {
        handleFirestoreError(error, OperationType.LIST, LEADERBOARD_COLLECTION);
      } catch (wrapped) {
        if (onError && wrapped instanceof Error) {
          onError(wrapped);
        }
      }
    }
  );
}

export async function submitPersonalBestToLeaderboard(
  user: User,
  snapshot: LeaderboardMatchSnapshot
): Promise<{
  status: 'CREATED' | 'UPDATED_RECORD' | 'NOT_HIGHER' | 'UNVERIFIED';
  entry?: LeaderboardEntry;
  prevEfficiencyPct?: number;
}> {
  if (!user.emailVerified) {
    return { status: 'UNVERIFIED' };
  }

  const docPath = `${LEADERBOARD_COLLECTION}/${user.uid}`;
  const docRef = doc(db, LEADERBOARD_COLLECTION, user.uid);

  let existingSnap;
  try {
    existingSnap = await getDoc(docRef);
  } catch (error) {
    handleFirestoreError(error, OperationType.GET, docPath);
  }

  const sanitizedAlias = sanitizeDisplayAlias(
    loadSavedLeaderboardAlias() || user.displayName || snapshot.displayAlias
  );

  const normalized: LeaderboardMatchSnapshot = {
    ...snapshot,
    displayAlias: sanitizedAlias,
    leadCharacterId: sanitizeCharacterId(snapshot.leadCharacterId),
    efficiencyPct: clampLeaderboardInt(snapshot.efficiencyPct, 0, 100),
    boardRecoveryPct: clampLeaderboardInt(snapshot.boardRecoveryPct, 0, 100),
    teamSynergyPct: clampLeaderboardInt(snapshot.teamSynergyPct, 0, 100),
    tierLabel: (snapshot.tierLabel.trim() || 'Transición Parcial').slice(0, 48),
    round: clampLeaderboardInt(snapshot.round, 1, 20),
    commonCount: clampLeaderboardInt(snapshot.commonCount, 0, 40),
    totalResourceTiles: clampLeaderboardInt(snapshot.totalResourceTiles, 1, 40),
    totalCooperativeActions: clampLeaderboardInt(snapshot.totalCooperativeActions, 0, 9999),
    playersCount: clampLeaderboardInt(snapshot.playersCount, 2, 8),
    teamSummary: (snapshot.teamSummary.trim() || 'Equipo Cooperativo').slice(0, 120)
  };

  if (!existingSnap.exists()) {
    try {
      await setDoc(docRef, {
        uid: user.uid,
        ...normalized,
        isPublic: true,
        createdAt: serverTimestamp(),
        updatedAt: serverTimestamp()
      });
    } catch (error) {
      handleFirestoreError(error, OperationType.CREATE, docPath);
    }

    const createdEntry: LeaderboardEntry = {
      uid: user.uid,
      ...normalized,
      isPublic: true,
      createdAtMs: Date.now(),
      updatedAtMs: Date.now()
    };
    markLocalBestSynced(normalized);
    return { status: 'CREATED', entry: createdEntry };
  }

  const existingEntry = docToLeaderboardEntry(
    existingSnap.id,
    existingSnap.data() as Record<string, unknown>
  );

  if (!isRecordBetter(normalized, existingEntry)) {
    saveLocalBestRecordIfBetter(existingEntry, false);
    return {
      status: 'NOT_HIGHER',
      entry: existingEntry,
      prevEfficiencyPct: existingEntry.efficiencyPct
    };
  }

  try {
    await updateDoc(docRef, {
      ...normalized,
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, docPath);
  }

  const updatedEntry: LeaderboardEntry = {
    uid: user.uid,
    ...normalized,
    isPublic: true,
    createdAtMs: existingEntry.createdAtMs,
    updatedAtMs: Date.now()
  };
  markLocalBestSynced(normalized);
  return {
    status: 'UPDATED_RECORD',
    entry: updatedEntry,
    prevEfficiencyPct: existingEntry.efficiencyPct
  };
}
