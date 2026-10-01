import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { Patient } from '../../patients/patient.models';

/** What the card shows: the chart's own record, so MRN and address are the stored ones. */
export type SelectedPatient = Pick<
  Patient,
  'id' | 'mrn' | 'firstName' | 'lastName' | 'dateOfBirth' | 'biologicalSex' | 'phoneNumber' | 'addressLine' | 'city' | 'isActive'
>;

/** The patient a new visit is being opened for, with a way back to their record or to pick someone else. */
@Component({
  selector: 'his-emr-selected-patient-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, TranslatePipe],
  template: `
    <article class="patient-card">
      <span class="patient-card__caption">{{ 'emr.s.selectedPatient' | translate }}</span>
      <div class="patient-card__head">
        <span class="patient-card__avatar" aria-hidden="true">{{ initials() }}</span>
        <div class="patient-card__identity">
          <span class="patient-card__name">
            {{ patient().firstName }} {{ patient().lastName }}
            @if (patient().isActive) {
              <span class="patient-card__status">{{ 'emr.s.active' | translate }}</span>
            }
          </span>
          <span class="patient-card__mrn">MRN: {{ patient().mrn }}</span>
        </div>
        @if (!readonly()) {
          <div class="patient-card__actions">
            <a class="patient-card__link" [routerLink]="['/patients', patient().id, 'edit']">
              <i class="pi pi-pencil" aria-hidden="true"></i>
              {{ 'emr.s.edit' | translate }}
            </a>
            <button type="button" class="patient-card__link" (click)="changePatient.emit()">
              {{ 'emr.s.changePatient' | translate }}
            </button>
          </div>
        }
      </div>
      <ul class="patient-card__facts" role="list">
        <li>
          <i class="pi pi-user" aria-hidden="true"></i>
          {{ patient().biologicalSex }} · {{ age() }} {{ 'emr.s.years' | translate }} ·
          {{ 'emr.s.dob' | translate }}: {{ patient().dateOfBirth }}
        </li>
        @if (patient().phoneNumber) {
          <li><i class="pi pi-phone" aria-hidden="true"></i> <span dir="ltr">{{ patient().phoneNumber }}</span></li>
        }
        @if (address(); as address) {
          <li><i class="pi pi-map-marker" aria-hidden="true"></i> {{ address }}</li>
        }
      </ul>
    </article>
  `,
  styleUrl: './selected-patient-card.component.scss',
})
export class SelectedPatientCardComponent {
  readonly patient = input.required<SelectedPatient>();
  /** The summary step shows the card without its edit / change actions. */
  readonly readonly = input(false);

  readonly changePatient = output<void>();

  protected readonly initials = computed(() => {
    const patient = this.patient();
    return `${patient.firstName.charAt(0)}${patient.lastName.charAt(0)}`.toUpperCase();
  });

  protected readonly age = computed(() => {
    const born = new Date(this.patient().dateOfBirth);
    const today = new Date();
    const age = today.getFullYear() - born.getFullYear();
    const beforeBirthday =
      today.getMonth() < born.getMonth() || (today.getMonth() === born.getMonth() && today.getDate() < born.getDate());

    return beforeBirthday ? age - 1 : age;
  });

  protected readonly address = computed(() => {
    const { addressLine, city } = this.patient();
    return [addressLine, city].filter((part) => !!part?.trim()).join(' - ');
  });
}
