import { DsAlert, DsHeading, DsParagraph } from '@altinn/altinn-components';

import { TechnicalErrorParagraphs } from '../common/TechnicalErrorParagraphs';

export interface RequestErrorAlertProps {
  heading: string;
  /** Already translated: what went wrong, when it is something the user can act on */
  message?: string;
  details?: { status: string; time: string; traceId?: string } | null;
}

export const RequestErrorAlert = ({ heading, message, details }: RequestErrorAlertProps) => (
  <DsAlert
    role='alert'
    data-color='danger'
    data-size='sm'
  >
    <DsHeading
      level={2}
      data-size='2xs'
    >
      {heading}
    </DsHeading>
    {message && <DsParagraph data-size='sm'>{message}</DsParagraph>}
    {details && (
      <TechnicalErrorParagraphs
        size='xs'
        status={details.status}
        time={details.time}
        traceId={details.traceId}
      />
    )}
  </DsAlert>
);
