import { ComponentFixture, TestBed } from '@angular/core/testing';
import { VideoComment } from '@domain/videos/video-engagement';
import { CommentItemComponent } from './comment-item.component';

function comment(overrides: Partial<VideoComment> = {}): VideoComment {
  return {
    id: 7,
    content: 'Great clip!',
    createdAt: new Date('2026-12-01T00:00:00Z'),
    updatedAt: null,
    author: { userId: 'user-2', displayName: 'Grace', profileImageUrl: null },
    ...overrides,
  };
}

function buttonWithText(
  fixture: ComponentFixture<CommentItemComponent>,
  text: string,
): HTMLButtonElement | undefined {
  return Array.from(
    (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button'),
  ).find((button) => button.textContent?.trim() === text);
}

describe('CommentItemComponent', () => {
  let fixture: ComponentFixture<CommentItemComponent>;
  let component: CommentItemComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CommentItemComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(CommentItemComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('comment', comment());
  });

  it('renders the author, content, and relative date', () => {
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('Grace');
    expect(text).toContain('Great clip!');
    expect(text).not.toContain('(edited)');
  });

  it('renders the author avatar when a profile image URL is present', () => {
    fixture.componentRef.setInput(
      'comment',
      comment({
        author: {
          userId: 'user-2',
          displayName: 'Grace',
          profileImageUrl: 'https://img/grace.png',
        },
      }),
    );
    fixture.detectChanges();

    const image =
      (fixture.nativeElement as HTMLElement).querySelector<HTMLImageElement>('img');

    expect(image?.getAttribute('src')).toBe('https://img/grace.png');
  });

  it('shows an edited marker when updatedAt is set', () => {
    fixture.componentRef.setInput(
      'comment',
      comment({ updatedAt: new Date('2026-12-02T00:00:00Z') }),
    );
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('(edited)');
  });

  it('hides edit and delete affordances by default', () => {
    fixture.detectChanges();

    expect(buttonWithText(fixture, 'Edit')).toBeUndefined();
    expect(buttonWithText(fixture, 'Delete')).toBeUndefined();
  });

  it('emits trimmed content when an edited comment is saved', async () => {
    const saved = new Promise<string>((resolve) =>
      component.saved.subscribe((value) => resolve(value)),
    );
    fixture.componentRef.setInput('canEdit', true);
    fixture.detectChanges();

    buttonWithText(fixture, 'Edit')?.click();
    fixture.detectChanges();

    const textarea = (fixture.nativeElement as HTMLElement).querySelector<HTMLTextAreaElement>(
      'textarea',
    );
    textarea!.value = '  Updated text  ';
    textarea!.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    buttonWithText(fixture, 'Save')?.click();

    await expect(saved).resolves.toBe('Updated text');
  });

  it('requires confirmation before emitting delete', async () => {
    const paths: string[] = [];
    const deleted = new Promise<void>((resolve) => component.deleted.subscribe(() => resolve()));
    fixture.componentRef.setInput('canDelete', true);
    fixture.detectChanges();

    buttonWithText(fixture, 'Delete')?.click();
    fixture.detectChanges();
    paths.push(buttonWithText(fixture, 'Confirm delete') ? 'confirm-shown' : 'missing');

    buttonWithText(fixture, 'Confirm delete')?.click();

    await deleted;
    expect(paths).toEqual(['confirm-shown']);
  });
});
