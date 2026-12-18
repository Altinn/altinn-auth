export interface Request {
  id: string;
  type: 'consent' | 'systemuser' | 'agentsystemuser' | 'accessrequest';
  createdDate: string;
  displayPartyName: string;
  displayPartyType: 'person' | 'company' | 'system';
  isSubUnit?: boolean;
  partyUuid?: string;
  organizationIdentifier?: string;
  description?: string;
  numberOfRequests?: number;
}

export type ProcessedStatus = 'approved' | 'approvedWithAdjustments' | 'rejected';

export const isApprovedStatus = (status?: ProcessedStatus): boolean =>
  status === 'approved' || status === 'approvedWithAdjustments';

export const processedStatusLabelKey: Record<ProcessedStatus, string> = {
  approved: 'request_page.review_approved',
  approvedWithAdjustments: 'request_page.review_approved_with_adjustments',
  rejected: 'request_page.review_rejected',
};
