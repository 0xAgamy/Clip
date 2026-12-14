import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormGroup } from '@angular/forms';
import { UsersFacade } from '@application/users/users.facade';
import { SecuritySettingsComponent } from './security-settings.component';

type SecurityForm = FormGroup<{
  currentPassword: FormGroup['controls']['currentPassword'];
  newPassword: FormGroup['controls']['newPassword'];
  confirmPassword: FormGroup['controls']['confirmPassword'];
}>;

describe('SecuritySettingsComponent', () => {
  let fixture: ComponentFixture<SecuritySettingsComponent>;
  let changePassword: ReturnType<typeof vi.fn<UsersFacade['changePassword']>>;

  beforeEach(async () => {
    changePassword = vi.fn<UsersFacade['changePassword']>().mockResolvedValue(undefined);

    await TestBed.configureTestingModule({
      imports: [SecuritySettingsComponent],
      providers: [{ provide: UsersFacade, useValue: { changePassword } }],
    }).compileComponents();

    fixture = TestBed.createComponent(SecuritySettingsComponent);
    fixture.detectChanges();
  });

  function form(): SecurityForm {
    return (fixture.componentInstance as unknown as { form: SecurityForm }).form;
  }

  async function submit(): Promise<void> {
    const component = fixture.componentInstance as unknown as {
      submit: () => Promise<void>;
    };
    await component.submit();
  }

  it('submits matching passwords and clears the form', async () => {
    form().setValue({
      currentPassword: 'old-secret',
      newPassword: 'new-secret',
      confirmPassword: 'new-secret',
    });

    await submit();

    expect(changePassword).toHaveBeenCalledWith({
      currentPassword: 'old-secret',
      newPassword: 'new-secret',
    });
    expect(form().controls.currentPassword.value).toBe('');
  });

  it('blocks submission when the confirmation does not match', async () => {
    form().setValue({
      currentPassword: 'old-secret',
      newPassword: 'new-secret',
      confirmPassword: 'different-secret',
    });

    expect(form().hasError('passwordMismatch')).toBe(true);

    await submit();

    expect(changePassword).not.toHaveBeenCalled();
  });

  it('blocks a too-short new password', async () => {
    form().setValue({
      currentPassword: 'old-secret',
      newPassword: 'abc',
      confirmPassword: 'abc',
    });

    await submit();

    expect(changePassword).not.toHaveBeenCalled();
    expect(form().controls.newPassword.hasError('minlength')).toBe(true);
  });
});
