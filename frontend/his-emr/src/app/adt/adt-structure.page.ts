import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { BedInfo, Room, Ward } from './adt.models';
import { AdtService } from './adt.service';

/**
 * Ward/room/bed structure admin (spec §8). Occupancy is read-only here — it changes only through
 * admissions/transfers/discharges; the only manual state change is in/out of service.
 */
@Component({
  selector: 'his-emr-adt-structure-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, AppShellLayoutComponent, EmrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="adt-structure">
        <h1>Wards, Rooms &amp; Beds</h1>

        <div class="adt-structure__columns">
          <section class="adt-structure__column">
            <h2>Wards</h2>
            <p-table [value]="wards()" selectionMode="single" (onRowSelect)="selectWard($any($event.data))">
              <ng-template #header>
                <tr><th>Code</th><th>Name</th><th>Active</th></tr>
              </ng-template>
              <ng-template #body let-ward>
                <tr [pSelectableRow]="ward" [class.adt-structure__row--selected]="ward.id === selectedWard()?.id">
                  <td>{{ ward.code }}</td>
                  <td>{{ ward.nameEn }}{{ ward.nameAr ? ' · ' + ward.nameAr : '' }}</td>
                  <td>{{ ward.isActive ? 'Yes' : 'No' }}</td>
                </tr>
              </ng-template>
            </p-table>

            <form [formGroup]="wardForm" (ngSubmit)="createWard()" class="adt-structure__form">
              <gl-input label="Code" formControlName="code" />
              <gl-input label="Name (English)" formControlName="nameEn" />
              <gl-input label="Name (Arabic)" formControlName="nameAr" />
              <label class="adt-structure__field" for="adt-ward-care-level">
                Care level
                <p-select inputId="adt-ward-care-level" formControlName="careLevel" [options]="careLevels" />
              </label>
              <gl-button [loading]="saving()" [disabled]="wardForm.invalid" (pressed)="createWard()">Add Ward</gl-button>
            </form>
          </section>

          <section class="adt-structure__column">
            <h2>Rooms {{ selectedWard() ? '— ' + selectedWard()!.nameEn : '' }}</h2>
            @if (!selectedWard()) {
              <p class="adt-structure__empty">Select a ward.</p>
            } @else {
              <p-table [value]="rooms()" selectionMode="single" (onRowSelect)="selectRoom($any($event.data))">
                <ng-template #header>
                  <tr><th>Code</th><th>Name</th><th>Active</th></tr>
                </ng-template>
                <ng-template #body let-room>
                  <tr [pSelectableRow]="room" [class.adt-structure__row--selected]="room.id === selectedRoom()?.id">
                    <td>{{ room.code }}</td>
                    <td>{{ room.nameEn ?? '—' }}</td>
                    <td>{{ room.isActive ? 'Yes' : 'No' }}</td>
                  </tr>
                </ng-template>
              </p-table>

              <form [formGroup]="roomForm" (ngSubmit)="createRoom()" class="adt-structure__form">
                <gl-input label="Code" formControlName="code" />
                <gl-input label="Name" formControlName="nameEn" />
                <gl-button [loading]="saving()" [disabled]="roomForm.invalid" (pressed)="createRoom()">Add Room</gl-button>
              </form>
            }
          </section>

          <section class="adt-structure__column">
            <h2>Beds {{ selectedRoom() ? '— Room ' + selectedRoom()!.code : '' }}</h2>
            @if (!selectedRoom()) {
              <p class="adt-structure__empty">Select a room.</p>
            } @else {
              <p-table [value]="beds()">
                <ng-template #header>
                  <tr><th>Code</th><th>Status</th><th>Actions</th></tr>
                </ng-template>
                <ng-template #body let-bed>
                  <tr>
                    <td>{{ bed.code }}</td>
                    <td>{{ bed.status }}</td>
                    <td>
                      @if (bed.status === 'Available') {
                        <gl-button variant="ghost" (pressed)="setBedService(bed, false)">Out of Service</gl-button>
                      } @else if (bed.status === 'OutOfService') {
                        <gl-button variant="ghost" (pressed)="setBedService(bed, true)">Return to Service</gl-button>
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>

              <form [formGroup]="bedForm" (ngSubmit)="createBed()" class="adt-structure__form">
                <gl-input label="Code" formControlName="code" />
                <gl-button [loading]="saving()" [disabled]="bedForm.invalid" (pressed)="createBed()">Add Bed</gl-button>
              </form>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
})
export class AdtStructurePage implements OnInit {
  private readonly adtService = inject(AdtService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly wards = signal<Ward[]>([]);
  protected readonly rooms = signal<Room[]>([]);
  protected readonly beds = signal<BedInfo[]>([]);
  protected readonly selectedWard = signal<Ward | null>(null);
  protected readonly selectedRoom = signal<Room | null>(null);
  protected readonly saving = signal(false);

  protected readonly wardForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    nameEn: ['', Validators.required],
    nameAr: [''],
    careLevel: ['General'],
  });

  protected readonly careLevels = ['General', 'HighDependency', 'IntensiveCare'];

  protected readonly roomForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    nameEn: [''],
  });

  protected readonly bedForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
  });

  ngOnInit(): void {
    this.loadWards();
  }

  protected selectWard(ward: Ward): void {
    this.selectedWard.set(ward);
    this.selectedRoom.set(null);
    this.beds.set([]);
    this.adtService.listRooms(ward.id).subscribe((rooms) => this.rooms.set(rooms));
  }

  protected selectRoom(room: Room): void {
    this.selectedRoom.set(room);
    this.adtService.listBeds(room.id).subscribe((beds) => this.beds.set(beds));
  }

  protected createWard(): void {
    if (this.wardForm.invalid) {
      return;
    }

    const value = this.wardForm.getRawValue();
    this.saving.set(true);

    this.adtService.createWard(value.code, value.nameEn, value.nameAr || null, value.careLevel).subscribe({
      next: () => {
        this.toastService.success('Ward created.');
        this.wardForm.reset({ code: '', nameEn: '', nameAr: '' });
        this.saving.set(false);
        this.loadWards();
      },
      error: () => {
        this.toastService.error('Failed to create ward.');
        this.saving.set(false);
      },
    });
  }

  protected createRoom(): void {
    const ward = this.selectedWard();

    if (this.roomForm.invalid || !ward) {
      return;
    }

    const value = this.roomForm.getRawValue();
    this.saving.set(true);

    this.adtService.createRoom(ward.id, value.code, value.nameEn || null).subscribe({
      next: () => {
        this.toastService.success('Room created.');
        this.roomForm.reset({ code: '', nameEn: '' });
        this.saving.set(false);
        this.selectWard(ward);
      },
      error: () => {
        this.toastService.error('Failed to create room.');
        this.saving.set(false);
      },
    });
  }

  protected createBed(): void {
    const room = this.selectedRoom();

    if (this.bedForm.invalid || !room) {
      return;
    }

    this.saving.set(true);

    this.adtService.createBed(room.id, this.bedForm.getRawValue().code).subscribe({
      next: () => {
        this.toastService.success('Bed created.');
        this.bedForm.reset({ code: '' });
        this.saving.set(false);
        this.selectRoom(room);
      },
      error: () => {
        this.toastService.error('Failed to create bed.');
        this.saving.set(false);
      },
    });
  }

  protected setBedService(bed: BedInfo, inService: boolean): void {
    this.adtService.setBedServiceState(bed.id, inService).subscribe({
      next: () => {
        this.toastService.success(inService ? 'Bed returned to service.' : 'Bed taken out of service.');
        const room = this.selectedRoom();
        if (room) {
          this.selectRoom(room);
        }
      },
      error: () => this.toastService.error('Failed to update the bed.'),
    });
  }

  private loadWards(): void {
    this.adtService.listWards(true).subscribe({
      next: (wards) => this.wards.set(wards),
      error: () => this.toastService.error('Failed to load wards.'),
    });
  }
}
