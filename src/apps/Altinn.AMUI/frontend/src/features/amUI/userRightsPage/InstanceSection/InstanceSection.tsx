import React from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert, DsHeading, DsParagraph } from '@altinn/altinn-components';
import { useParams } from 'react-router';

import { InstanceList } from '@/features/amUI/common/InstanceList/InstanceList';
import { instanceRowId } from '@/features/amUI/common/InstanceList/instanceListUtils';
import { DelegationAction, EditModal } from '@/features/amUI/common/DelegationModal/EditModal';
import { InstanceInfo } from '@/features/amUI/common/DelegationModal/Instance/InstanceInfo';
import { type InstanceDelegation, useGetInstancesQuery } from '@/rtk/features/instanceApi';
import {
  RestoreFocusFallback,
  RestoreFocusProvider,
  useRestoreFocus,
  useRestoreFocusContext,
} from '@/features/amUI/common/RestoreFocus';
import { useCanGiveAccess } from '@/resources/hooks/useCanGiveAccess';

import { usePartyRepresentation } from '../../common/PartyRepresentationContext/PartyRepresentationContext';

import classes from './InstanceSection.module.css';

const INSTANCES_HEADING_ID = 'instances_title';

const InstanceSectionContent = ({ isReportee = false }: { isReportee?: boolean }) => {
  const { t, i18n } = useTranslation();
  const { toParty, actingParty, fromParty } = usePartyRepresentation();

  const modalRef = React.useRef<HTMLDialogElement>(null);
  const [selectedInstance, setSelectedInstance] = React.useState<InstanceDelegation | null>(null);
  const restoreFocusContext = useRestoreFocusContext();

  const { id } = useParams();
  const canGiveAccess = useCanGiveAccess(id ?? '', isReportee);

  const {
    data: instances = [],
    isLoading,
    isError,
  } = useGetInstancesQuery(
    {
      party: actingParty?.id || '',
      from: fromParty?.id,
      to: toParty?.id,
      language: i18n.language,
    },
    {
      skip: !actingParty?.id || !fromParty?.id || !toParty?.id,
    },
  );

  return (
    <div className={classes.instanceSectionContainer}>
      <DsHeading
        level={2}
        data-size='xs'
        id={INSTANCES_HEADING_ID}
      >
        {t('user_rights_page.instances_title')}
      </DsHeading>
      {isError && (
        <DsAlert
          role='alert'
          data-color='danger'
        >
          <DsParagraph>{t('common.general_error_paragraph')}</DsParagraph>
        </DsAlert>
      )}
      {!isError && (
        <RestoreFocusFallback>
          <InstanceList
            instances={instances}
            isLoading={isLoading}
            onSelect={(instance) => {
              setSelectedInstance(instance);
              modalRef.current?.showModal();
            }}
          />
        </RestoreFocusFallback>
      )}
      <EditModal
        ref={modalRef}
        ariaLabel={t('delegation_modal.aria_label.instance')}
        onClose={() => {
          // Request focus synchronously before clearing state. If the instance was revoked inside
          // the modal its row is gone, so fall back to the section heading instead of <body>.
          if (selectedInstance) {
            restoreFocusContext?.requestFocus(
              instanceRowId(selectedInstance),
              INSTANCES_HEADING_ID,
            );
          }
          setSelectedInstance(null);
        }}
      >
        {selectedInstance && (
          <InstanceInfo
            resource={selectedInstance.resource}
            instanceUrn={selectedInstance.instance.refId}
            dialogLookup={selectedInstance.dialogLookup}
            permissions={
              instances.find((i) => instanceRowId(i) === instanceRowId(selectedInstance))
                ?.permissions
            }
            availableActions={[
              ...(canGiveAccess ? [DelegationAction.DELEGATE] : []),
              DelegationAction.REVOKE,
            ]}
          />
        )}
      </EditModal>
    </div>
  );
};

export const InstanceSection = ({ isReportee = false }: { isReportee?: boolean }) => {
  const restoreFocus = useRestoreFocus();
  return (
    <RestoreFocusProvider restoreFocus={restoreFocus}>
      <InstanceSectionContent isReportee={isReportee} />
    </RestoreFocusProvider>
  );
};
