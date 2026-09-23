import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { QueueBoardPage, allowedTargets } from './queue-board.page';
import { QueueBoard, QueueBoardActionResult, QueueBoardCard, QueueStage } from './queue.models';
import { QueueService } from './queue.service';

function card(id: string, stage: QueueStage, overrides: Partial<QueueBoardCard> = {}): QueueBoardCard {
  return {
    id,
    patientId: 'p1',
    patientName: 'Test Patient',
    patientMrn: 'MRN-1',
    medicationDisplay: 'Amoxicillin 500 mg',
    doseDisplay: '500 mg',
    frequencyDisplay: 'TDS',
    priority: 'Routine',
    status: stage === 'New' ? 'Received' : stage === 'Preparing' ? 'ReadyForPreparation' : stage === 'Ready' ? 'Prepared' : 'Dispensed',
    stage,
    orderVersion: 1,
    receivedAt: '2026-06-01T08:00:00Z',
    statusChangedAt: '2026-06-01T08:00:00Z',
    ageMinutes: 6,
    stageMinutes: 6,
    slaMinutes: 5,
    isSlaBreached: true,
    pharmacyLocationId: null,
    pharmacyLocationName: null,
    medicationConceptId: 'c1',
    isControlled: false,
    isHighAlert: false,
    isVerifiedForCurrentVersion: false,
    openClarificationCount: 0,
    remainingQuantity: null,
    ...overrides,
  };
}

const BOARD: QueueBoard = {
  generatedAt: '2026-06-01T08:06:00Z',
  sla: [],
  stages: [
    { stage: 'New', count: 12, breachedCount: 1, cards: [card('n1', 'New'), card('n2', 'New', { isSlaBreached: false, stageMinutes: 2 })] },
    { stage: 'Preparing', count: 1, breachedCount: 0, cards: [card('p1', 'Preparing')] },
    { stage: 'Delivered', count: 2, breachedCount: 0, cards: [card('d1', 'Delivered'), card('d2', 'Delivered')] },
  ],
};

type PageInternals = {
  columns: () => { stage: QueueStage; count: number; cards: QueueBoardCard[] }[];
  selectedIds: () => ReadonlySet<string>;
  toggleSelected: (id: string, selected: boolean) => void;
  selectedIn: (...stages: QueueStage[]) => boolean;
  move: (ids: string[], target: QueueStage) => void;
  bulkVerify: () => void;
  printSelected: () => void;
  canDrop: (from: QueueStage, to: QueueStage) => boolean;
  stageAge: (c: QueueBoardCard) => string;
  moveLabel: (c: QueueBoardCard, target: QueueStage) => string;
  loadError: () => string | null;
};

/**
 * The board's decisions with the template stubbed out (HIS-062): every column is drawn even when
 * the server sends none, a drop is only offered where the server would take it, a refusal reaches
 * the pharmacist as the state machine's own words, the bulk buttons act on a homogeneous selection
 * only, and printing walks the selected delivered orders through the labels page.
 */
describe('QueueBoardPage', () => {
  const service = { board: jest.fn(), moveOrders: jest.fn(), bulkVerify: jest.fn() };
  const toast = { success: jest.fn(), error: jest.fn(), info: jest.fn() };
  const granted = new Set(['pharmacy:orders:progress', 'pharmacy:verification:perform', 'pharmacy:dispense:label']);

  function create(): PageInternals {
    TestBed.configureTestingModule({
      imports: [QueueBoardPage],
      providers: [
        provideRouter([]),
        { provide: QueueService, useValue: service },
        { provide: ToastService, useValue: toast },
        { provide: PermissionService, useValue: { hasPermission: (code: string) => granted.has(code) } },
        {
          provide: TranslateService,
          useValue: { instant: (key: string) => key, currentLang: () => 'en', onLangChange: of(), get: (key: string) => of(key) },
        },
      ],
    });
    TestBed.overrideComponent(QueueBoardPage, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(QueueBoardPage);
    fixture.detectChanges();
    return fixture.componentInstance as unknown as PageInternals;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    service.board.mockReturnValue(of(BOARD));
  });

  it('draws every column in order -- the five pipeline stages then the three §12 lanes -- with the server count not the card count', () => {
    const page = create();

    expect(page.columns().map((c) => c.stage)).toEqual([
      'New',
      'Verifying',
      'Preparing',
      'Ready',
      'Delivered',
      'Modified',
      'Held',
      'Discontinued',
    ]);
    expect(page.columns()[0].count).toBe(12);
    expect(page.columns()[0].cards).toHaveLength(2);
    expect(page.columns()[1].count).toBe(0);
    expect(page.stageAge(card('x', 'New', { stageMinutes: 125 }))).toBe('2 board.hoursShort 5 board.minutesShort');
  });

  it('only offers the drops the server would take, mirroring its table', () => {
    const page = create();

    expect(allowedTargets('New')).toEqual(['Verifying']);
    expect(allowedTargets('Verifying')).toEqual([]); // Preparing needs a verification
    expect(allowedTargets('Ready')).toEqual(['Ready']); // Prepared → ReadyForPickup
    expect(page.canDrop('New', 'Verifying')).toBe(true);
    expect(page.canDrop('New', 'Delivered')).toBe(false);
    expect(page.canDrop('New', 'New')).toBe(false);
    expect(page.moveLabel(card('r', 'Ready', { status: 'Prepared' }), 'Ready')).toBe('board.actions.readyForPickup');
    expect(page.moveLabel(card('p', 'Preparing'), 'Ready')).toBe('board.actions.markPrepared');
  });

  it("surfaces a refused move as the state machine's own message and reloads", () => {
    const refused: QueueBoardActionResult = {
      succeededCount: 0,
      refusedCount: 1,
      outcomes: [{ pharmacyOrderId: 'n1', succeeded: false, code: 'PharmacyOrder.VerificationRequired', message: 'Preparing needs a verification.' }],
    };
    service.moveOrders.mockReturnValue(of(refused));
    const page = create();

    page.move(['n1'], 'Preparing');

    expect(service.moveOrders).toHaveBeenCalledWith(['n1'], 'Preparing');
    expect(toast.error).toHaveBeenCalledWith('Preparing needs a verification.');
    expect(service.board).toHaveBeenCalledTimes(2);
  });

  it('reports a mixed bulk outcome as one toast and drops the selection', () => {
    service.bulkVerify.mockReturnValue(
      of({
        succeededCount: 1,
        refusedCount: 2,
        outcomes: [
          { pharmacyOrderId: 'n1', succeeded: true, code: null, message: null },
          { pharmacyOrderId: 'n2', succeeded: false, code: 'PharmacyVerification.ReviewRequired', message: 'Controlled.' },
          { pharmacyOrderId: 'n3', succeeded: false, code: 'PharmacyVerification.ReviewRequired', message: 'Allergies.' },
        ],
      } satisfies QueueBoardActionResult),
    );
    const page = create();
    page.toggleSelected('n1', true);
    page.toggleSelected('n2', true);

    expect(page.selectedIn('New', 'Verifying')).toBe(true);
    page.bulkVerify();

    expect(service.bulkVerify).toHaveBeenCalledWith(['n1', 'n2']);
    expect(toast.info).toHaveBeenCalledWith('1 board.verified — Controlled. (2 board.refusedCount)');
    expect(page.selectedIds().size).toBe(0);
  });

  it('acts on a homogeneous selection only, and prints the delivered ones through the labels page in turn', () => {
    const page = create();
    const navigate = jest.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    page.toggleSelected('n1', true);
    page.toggleSelected('p1', true);
    expect(page.selectedIn('New', 'Verifying')).toBe(false);
    expect(page.selectedIn('Preparing', 'Ready')).toBe(false);

    page.toggleSelected('n1', false);
    page.toggleSelected('p1', false);
    page.toggleSelected('d1', true);
    page.toggleSelected('d2', true);
    expect(page.selectedIn('Delivered')).toBe(true);

    page.printSelected();
    expect(navigate).toHaveBeenCalledWith(['/queue', 'd1', 'labels'], { queryParams: { next: 'd2' } });
  });

  it('keeps the board and says so when a refresh fails', () => {
    service.moveOrders.mockReturnValue(
      of({ succeededCount: 1, refusedCount: 0, outcomes: [{ pharmacyOrderId: 'n1', succeeded: true, code: null, message: null }] }),
    );
    service.board.mockReturnValueOnce(of(BOARD)).mockReturnValueOnce(throwError(() => new Error('down')));
    const page = create();

    page.move(['n1'], 'Verifying');

    expect(toast.success).toHaveBeenCalledWith('1 board.moved');
    expect(page.columns()[0].count).toBe(12);
    expect(page.loadError()).toBe('board.loadError');
  });
});
