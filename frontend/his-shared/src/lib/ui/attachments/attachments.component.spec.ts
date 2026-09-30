import { TestBed } from '@angular/core/testing';
import { AttachmentsComponent, GlAttachment, GlAttachmentUpload } from './attachments.component';

function attachment(overrides: Partial<GlAttachment> = {}): GlAttachment {
  return {
    id: 'attachment-1',
    fileName: 'worksheet.pdf',
    contentType: 'application/pdf',
    fileSizeBytes: 2048,
    version: 1,
    isCurrent: true,
    classificationLabel: 'Compounding worksheet',
    uploadedAt: '2026-06-01T09:00:00Z',
    uploadedByName: 'Pat Pharm',
    effectiveDate: null,
    description: null,
    scanStatus: 'NotScanned',
    ...overrides,
  };
}

interface ComponentInternals {
  accept(): string;
  onFileChosen(event: Event, replacesAttachmentId: string | null): void;
}

function create(attachments: GlAttachment[] = [attachment()]) {
  const fixture = TestBed.createComponent(AttachmentsComponent);
  fixture.componentRef.setInput('attachments', attachments);
  fixture.componentRef.setInput('canUpload', true);
  fixture.detectChanges();
  return fixture;
}

// jsdom has no DataTransfer, so the FileList is built directly. A FileList is array-like with an
// item() accessor, which is all the component reads.
function fileInput(file: File | null): Event {
  const input = document.createElement('input');
  input.type = 'file';

  const files = file ? [file] : [];
  const list = {
    length: files.length,
    item: (index: number) => files[index] ?? null,
    ...files,
  } as unknown as FileList;

  Object.defineProperty(input, 'files', { value: list, writable: true });

  return { target: input } as unknown as Event;
}

describe('AttachmentsComponent (HIS-092)', () => {
  beforeEach(() => TestBed.configureTestingModule({ imports: [AttachmentsComponent] }));

  it('offers the accepted types to the picker as one accept string', () => {
    const fixture = create();
    const component = fixture.componentInstance as unknown as ComponentInternals;

    expect(component.accept()).toBe('application/pdf,image/jpeg,image/png,image/tiff,text/plain');
  });

  it('raises an upload with the chosen file, and says nothing when the picker is cancelled', () => {
    const fixture = create();
    const component = fixture.componentInstance as unknown as ComponentInternals;

    const raised: GlAttachmentUpload[] = [];
    fixture.componentInstance.upload.subscribe((value) => raised.push(value));

    component.onFileChosen(fileInput(null), null);
    expect(raised).toHaveLength(0);

    const file = new File(['batch record'], 'worksheet.pdf', { type: 'application/pdf' });
    component.onFileChosen(fileInput(file), null);

    expect(raised).toEqual([{ file, replacesAttachmentId: null }]);
  });

  it('says which version a replacement supersedes', () => {
    const fixture = create();
    const component = fixture.componentInstance as unknown as ComponentInternals;

    const raised: GlAttachmentUpload[] = [];
    fixture.componentInstance.upload.subscribe((value) => raised.push(value));

    const file = new File(['v2'], 'worksheet.pdf', { type: 'application/pdf' });
    component.onFileChosen(fileInput(file), 'attachment-1');

    expect(raised[0].replacesAttachmentId).toBe('attachment-1');
  });

  it('clears the input so the same file can be chosen twice after a failed upload', () => {
    const fixture = create();
    const component = fixture.componentInstance as unknown as ComponentInternals;

    const file = new File(['batch record'], 'worksheet.pdf', { type: 'application/pdf' });
    const event = fileInput(file);

    component.onFileChosen(event, null);

    expect((event.target as HTMLInputElement).value).toBe('');
  });
});
