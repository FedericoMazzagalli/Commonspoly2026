/**
 * dailyChallenge.ts
 * Clasificatoria Diaria en Firestore.
 * Re-exporta la configuración determinista y respaldo local desde ./dailyChallengeConfig.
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
  DAILY_CHALLENGES_COLLECTION,
  DailyChallengeEntry,
  sortDailyEntries
} from './dailyChallengeConfig';
import {
  clampLeaderboardInt,
  isRecordBetter,
  LeaderboardMatchSnapshot,
  loadSavedLeaderboardAlias
} from './leaderboardLocal';

export * from './dailyChallengeConfig';

function toMillis(ts: unknown): number | undefined {
  if (ts instanceof Timestamp) return ts.toMillis();
  if (ts && typeof ts === 'object' && 'toMillis' in ts && typeof (ts as { toMillis: () => number }).toMillis === 'function') {
    return (ts as { toMillis: () => number }).toMillis();
  }
  return undefined;
}

function docToDailyEntry(id: string, challengeDate: string, data: Record<string, unknown>): DailyChallengeEntry {
  return {
    uid: typeof data.uid === 'string' ? data.uid : id,
    challengeDate: typeof data.challengeDate === 'string' ? data.challengeDate : challengeDate,
    seedNumber: clampLeaderboardInt(Number(data.seedNumber ?? 1), 1, 4294967295),
    displayAlias: (typeof data.displayAlias === 'string' ? data.displayAlias : 'Cooperativa').slice(0, 48),
    leadCharacterId: (typeof data.leadCharacterId === 'string' ? data.leadCharacterId : 'carolina')
      .toLowerCase()
      .replace(/[^a-z0-9_-]/g, '')
      .slice(0, 32) || 'carolina',
    efficiencyPct: clampLeaderboardInt(Number(data.efficiencyPct ?? 0), 0, 100),
    boardRecoveryPct: clampLeaderboardInt(Number(data.boardRecoveryPct ?? 0), 0, 100),
    teamSynergyPct: clampLeaderboardInt(Number(data.teamSynergyPct ?? 0), 0, 100),
    tierLabel: (typeof data.tierLabel === 'string' ? data.tierLabel : 'Transición Parcial').slice(0, 48),
    result:
      data.result === 'VICTORY' || data.result === 'DRAW' || data.result === 'DEFEAT'
        ? data.result
        : 'DRAW',
    round: clampLeaderboardInt(Number(data.round ?? 1), 1, 20),
    commonCount: clampLeaderboardInt(Number(data.commonCount ?? 0), 0, 40),
    totalResourceTiles: clampLeaderboardInt(Number(data.totalResourceTiles ?? 22), 1, 40),
    totalCooperativeActions: clampLeaderboardInt(Number(data.totalCooperativeActions ?? 0), 0, 9999),
    isPublic: true,
    createdAtMs: toMillis(data.createdAt),
    updatedAtMs: toMillis(data.updatedAt)
  };
}

function buildDailyEntriesQuery(challengeDate: string, maxRows = 25) {
  return query(
    collection(db, DAILY_CHALLENGES_COLLECTION, challengeDate, 'entries'),
    where('efficiencyPct', '>=', 0),
    orderBy('efficiencyPct', 'desc'),
    limit(Math.min(50, Math.max(1, maxRows)))
  );
}

export async function fetchDailyLeaderboardOnce(
  challengeDate: string,
  maxRows = 25
): Promise<DailyChallengeEntry[]> {
  const path = `${DAILY_CHALLENGES_COLLECTION}/${challengeDate}/entries`;
  try {
    const snap = await getDocs(buildDailyEntriesQuery(challengeDate, maxRows));
    const list = snap.docs.map(d =>
      docToDailyEntry(d.id, challengeDate, d.data() as Record<string, unknown>)
    );
    return sortDailyEntries(list);
  } catch (error) {
    handleFirestoreError(error, OperationType.LIST, path);
  }
}

export function subscribeDailyLeaderboard(
  challengeDate: string,
  onData: (entries: DailyChallengeEntry[]) => void,
  onError?: (err: Error) => void,
  maxRows = 25
): Unsubscribe {
  const path = `${DAILY_CHALLENGES_COLLECTION}/${challengeDate}/entries`;
  return onSnapshot(
    buildDailyEntriesQuery(challengeDate, maxRows),
    snap => {
      const list = snap.docs.map(d =>
        docToDailyEntry(d.id, challengeDate, d.data() as Record<string, unknown>)
      );
      onData(sortDailyEntries(list));
    },
    error => {
      try {
        handleFirestoreError(error, OperationType.LIST, path);
      } catch (wrapped) {
        if (onError && wrapped instanceof Error) onError(wrapped);
      }
    }
  );
}

export async function submitDailyChallengeScore(
  user: User,
  snapshot: LeaderboardMatchSnapshot,
  challengeDate: string,
  seedNumber: number
): Promise<{
  status: 'CREATED' | 'UPDATED_RECORD' | 'NOT_HIGHER' | 'UNVERIFIED';
  entry?: DailyChallengeEntry;
  prevEfficiencyPct?: number;
}> {
  if (!user.emailVerified) {
    return { status: 'UNVERIFIED' };
  }

  const docPath = `${DAILY_CHALLENGES_COLLECTION}/${challengeDate}/entries/${user.uid}`;
  const docRef = doc(db, DAILY_CHALLENGES_COLLECTION, challengeDate, 'entries', user.uid);

  let existingSnap;
  try {
    existingSnap = await getDoc(docRef);
  } catch (error) {
    handleFirestoreError(error, OperationType.GET, docPath);
  }

  const alias = (
    loadSavedLeaderboardAlias() ||
    user.displayName ||
    snapshot.displayAlias ||
    'Cooperativa'
  )
    .trim()
    .slice(0, 48) || 'Cooperativa';

  const normalizedPayload = {
    uid: user.uid,
    challengeDate,
    seedNumber: clampLeaderboardInt(seedNumber, 1, 4294967295),
    displayAlias: alias,
    leadCharacterId:
      snapshot.leadCharacterId.toLowerCase().replace(/[^a-z0-9_-]/g, '').slice(0, 32) || 'carolina',
    efficiencyPct: clampLeaderboardInt(snapshot.efficiencyPct, 0, 100),
    boardRecoveryPct: clampLeaderboardInt(snapshot.boardRecoveryPct, 0, 100),
    teamSynergyPct: clampLeaderboardInt(snapshot.teamSynergyPct, 0, 100),
    tierLabel: (snapshot.tierLabel.trim() || 'Transición Parcial').slice(0, 48),
    result: snapshot.result,
    round: clampLeaderboardInt(snapshot.round, 1, 20),
    commonCount: clampLeaderboardInt(snapshot.commonCount, 0, 40),
    totalResourceTiles: clampLeaderboardInt(snapshot.totalResourceTiles, 1, 40),
    totalCooperativeActions: clampLeaderboardInt(snapshot.totalCooperativeActions, 0, 9999),
    isPublic: true as const
  };

  if (!existingSnap.exists()) {
    try {
      await setDoc(docRef, {
        ...normalizedPayload,
        createdAt: serverTimestamp(),
        updatedAt: serverTimestamp()
      });
    } catch (error) {
      handleFirestoreError(error, OperationType.CREATE, docPath);
    }
    return {
      status: 'CREATED',
      entry: {
        ...normalizedPayload,
        createdAtMs: Date.now(),
        updatedAtMs: Date.now()
      }
    };
  }

  const prevEntry = docToDailyEntry(
    existingSnap.id,
    challengeDate,
    existingSnap.data() as Record<string, unknown>
  );

  if (!isRecordBetter(normalizedPayload, prevEntry)) {
    return {
      status: 'NOT_HIGHER',
      entry: prevEntry,
      prevEfficiencyPct: prevEntry.efficiencyPct
    };
  }

  try {
    await updateDoc(docRef, {
      displayAlias: normalizedPayload.displayAlias,
      leadCharacterId: normalizedPayload.leadCharacterId,
      efficiencyPct: normalizedPayload.efficiencyPct,
      boardRecoveryPct: normalizedPayload.boardRecoveryPct,
      teamSynergyPct: normalizedPayload.teamSynergyPct,
      tierLabel: normalizedPayload.tierLabel,
      result: normalizedPayload.result,
      round: normalizedPayload.round,
      commonCount: normalizedPayload.commonCount,
      totalResourceTiles: normalizedPayload.totalResourceTiles,
      totalCooperativeActions: normalizedPayload.totalCooperativeActions,
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, docPath);
  }

  return {
    status: 'UPDATED_RECORD',
    entry: {
      ...normalizedPayload,
      createdAtMs: prevEntry.createdAtMs,
      updatedAtMs: Date.now()
    },
    prevEfficiencyPct: prevEntry.efficiencyPct
  };
}
