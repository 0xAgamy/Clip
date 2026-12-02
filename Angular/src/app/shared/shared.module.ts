import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ModalComponent } from './modal/modal.component';
import { AlertComponent } from './alert/alert.component';
import { FormAlertComponent } from './alert/form-alert.component';
import { EventBlockerDirective } from './directives/event-blocker.directive';

@NgModule({
  declarations: [
    ModalComponent,
    AlertComponent,
    FormAlertComponent,
    EventBlockerDirective,
  ],
  imports: [CommonModule],
  exports: [
    ModalComponent,
    AlertComponent,
    FormAlertComponent,
    EventBlockerDirective,
  ],
})
export class SharedModule {}
