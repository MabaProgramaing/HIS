import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

/** Which pharmacy record a document hangs off (spec §44; HIS-092). */
export type PharmacyAttachmentOwner =
  | 'FormularyEntry'
  | 'CompoundingOrder'
  | 'ControlledRegisterEntry'
  | 'ControlledDestruction'
  | 'OutpatientPrescription'
  | 'CounselingRecord'
  | 'PharmaceuticalAcceptance'
  | 'CommitteeMeeting'
  | 'PatientLeafletVersion';

/** What kind of document it is — which is what decides who may see it. */
export type PharmacyAttachmentClassification =
  | 'FormularyDecision'
  | 'CompoundingWorksheet'
  | 'ControlledEvidence'
  | 'DestructionCertificate'
  | 'ExternalPrescription'
  | 'CounselingMaterial'
  | 'AcceptanceEvidence'
  | 'Other';

export type AttachmentScanStatus = 'NotScanned' | 'Clean' | 'Infected';

export interface PharmacyAttachment {
  id: string;
  ownerType: PharmacyAttachmentOwner;
  ownerId: string;
  classification: PharmacyAttachmentClassification;
  version: number;
  supersededByAttachmentId: string | null;
  isCurrent: boolean;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  sha256Hash: string;
  storageProvider: string;
  scanStatus: AttachmentScanStatus;
  effectiveDate: string | null;
  uploadedAt: string;
  uploadedByUserId: string;
  uploadedByName: string;
  description: string | null;
}

export interface PharmacyAttachmentDownloadRecord {
  id: string;
  pharmacyAttachmentId: string;
  fileName: string;
  userId: string;
  userName: string;
  downloadedAt: string;
  hashVerified: boolean;
}

/**
 * Documents on pharmacy records (spec §44; HIS-092). The bytes go through multipart rather than a
 * base64 body, which would double them on the wire for nothing.
 */
@Injectable({ providedIn: 'root' })
export class PharmacyAttachmentService {
  private readonly apiClient = inject(ApiClient);

  list(
    ownerType: PharmacyAttachmentOwner,
    ownerId: string,
    includeSuperseded = false,
  ): Observable<PharmacyAttachment[]> {
    return this.apiClient.get<PharmacyAttachment[]>('/pharmacy/attachments', {
      ownerType,
      ownerId,
      includeSuperseded,
    });
  }

  upload(
    ownerType: PharmacyAttachmentOwner,
    ownerId: string,
    classification: PharmacyAttachmentClassification,
    file: File,
    replacesAttachmentId: string | null = null,
    description: string | null = null,
  ): Observable<PharmacyAttachment> {
    const form = new FormData();
    form.append('ownerType', ownerType);
    form.append('ownerId', ownerId);
    form.append('classification', classification);
    form.append('file', file, file.name);

    if (replacesAttachmentId) {
      form.append('replacesAttachmentId', replacesAttachmentId);
    }

    if (description) {
      form.append('description', description);
    }

    return this.apiClient.post<PharmacyAttachment>('/pharmacy/attachments', form);
  }

  /**
   * The bytes. Fetched through the ApiClient rather than followed as a bare link, so the download
   * goes over the same authenticated path as every other read — and so the server's download audit
   * sees it.
   */
  download(attachmentId: string): Observable<Blob> {
    return this.apiClient.getBlob(`/pharmacy/attachments/${attachmentId}/content`);
  }

  downloads(attachmentId: string | null = null): Observable<PharmacyAttachmentDownloadRecord[]> {
    return this.apiClient.get<PharmacyAttachmentDownloadRecord[]>('/pharmacy/attachments/downloads', {
      attachmentId: attachmentId ?? undefined,
    });
  }
}
