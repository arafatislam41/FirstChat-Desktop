import { PRECISION } from './date-evidence.js';

const confidenceWeight = Object.freeze({
  EXACT: 4,
  VERIFIED_DATE: 3,
  ESTIMATED: 2,
  RELATIVE: 1,
  UNKNOWN: 0,
});
const precisionOf = (candidate) => candidate.evidence?.precision ?? PRECISION.UNKNOWN;
const timeOf = (candidate) => candidate.evidence?.timestamp;

export function rankCandidates(candidates) {
  return [...candidates]
    .filter((candidate) => Number.isFinite(timeOf(candidate)))
    .sort((a, b) => {
      const confidence =
        (confidenceWeight[b.evidence.confidence] ?? 0) - (confidenceWeight[a.evidence.confidence] ?? 0);
      const precision = precisionOf(b) - precisionOf(a);
      return confidence || precision || timeOf(a) - timeOf(b) || a.ordinal - b.ordinal;
    });
}
export function mergeCandidate(existing, incoming) {
  if (!existing) return { ...incoming, observations: [incoming.evidence] };
  const replace =
    precisionOf(incoming) > precisionOf(existing) ||
    (precisionOf(incoming) === precisionOf(existing) && timeOf(incoming) < timeOf(existing));
  const selected = replace ? incoming : existing;
  return {
    ...selected,
    observations: [...(existing.observations || []), incoming.evidence].filter(Boolean).slice(-8),
  };
}
export class CandidateStore {
  constructor() {
    this.byFingerprint = new Map();
    this.ordinal = 0;
  }
  add(candidate) {
    if (!candidate?.fingerprint || !Number.isFinite(timeOf(candidate))) return null;
    const value = { ...candidate, ordinal: this.ordinal++ };
    const merged = mergeCandidate(this.byFingerprint.get(value.fingerprint), value);
    this.byFingerprint.set(value.fingerprint, merged);
    return merged;
  }
  ranked() {
    return rankCandidates([...this.byFingerprint.values()]);
  }
  best() {
    return this.ranked()[0] || null;
  }
  get size() {
    return this.byFingerprint.size;
  }
}
