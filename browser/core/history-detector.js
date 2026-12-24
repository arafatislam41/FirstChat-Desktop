export const HISTORY_RESULT = Object.freeze({
  FIRST_MESSAGE_VERIFIED: 'FIRST_MESSAGE_VERIFIED',
  EARLIEST_ACCESSIBLE_MESSAGE: 'EARLIEST_ACCESSIBLE_MESSAGE',
  HISTORY_UNAVAILABLE: 'HISTORY_UNAVAILABLE',
  HISTORY_LOADING_STALLED: 'HISTORY_LOADING_STALLED',
  PARTIAL_RESULT: 'PARTIAL_RESULT',
  ERROR: 'ERROR',
  BEGINNING_OF_AVAILABLE_HISTORY: 'BEGINNING_OF_AVAILABLE_HISTORY',
  POSSIBLE_BEGINNING: 'POSSIBLE_BEGINNING',
  INCOMPLETE_HISTORY: 'INCOMPLETE_HISTORY',
  NAVIGATION_STALLED: 'NAVIGATION_STALLED',
  SEARCH_FAILED: 'SEARCH_FAILED',
  CANCELLED: 'CANCELLED',
});

export function classifyHistoryBoundary(sample = {}) {
  const atBoundary = Boolean(sample.atBoundary);
  const stable = Boolean(sample.stable);
  const noLoading = Boolean(sample.noLoading);
  const hasEarliestMessage = Boolean(sample.earliestTimestamp?.timestamp);
  const contextual = [sample.profileHeader, sample.encryptionNotice, sample.introduction].filter(
    Boolean,
  ).length;
  const expectedEarlier =
    Number.isFinite(sample.expectedEarlierTimestamp) &&
    (!hasEarliestMessage || sample.expectedEarlierTimestamp < sample.earliestTimestamp.timestamp);
  const signals = { atBoundary, stable, noLoading, hasEarliestMessage, contextual };
  if (expectedEarlier)
    return { category: HISTORY_RESULT.INCOMPLETE_HISTORY, confidence: 'medium', signals };
  if (atBoundary && stable && noLoading && hasEarliestMessage && contextual >= 1)
    return {
      category: HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY,
      confidence: contextual >= 2 ? 'high' : 'medium',
      signals,
    };
  if (atBoundary && stable && noLoading && hasEarliestMessage)
    return { category: HISTORY_RESULT.POSSIBLE_BEGINNING, confidence: 'medium', signals };
  return { category: HISTORY_RESULT.NAVIGATION_STALLED, confidence: 'low', signals };
}
