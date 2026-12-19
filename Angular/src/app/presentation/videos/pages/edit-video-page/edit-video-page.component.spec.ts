import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormGroup } from '@angular/forms';
import { provideRouter } from '@angular/router';
import { GamesFacade } from '@application/games/games.facade';
import { VideosFacade } from '@application/videos/videos.facade';
import { Game } from '@domain/games/game';
import { VideoDetails } from '@domain/videos/video-details';
import { EditVideoPageComponent } from './edit-video-page.component';

const detail: VideoDetails = {
  publicId: 'video-1',
  title: 'Original title',
  description: 'Original description',
  videoUrl: 'https://cdn/video.mp4',
  thumbnailUrl: 'https://cdn/thumb.jpg',
  previewUrl: null,
  durationSeconds: 42,
  sizeBytes: 2048,
  status: 'ready',
  visibility: 'public',
  viewCount: 1200,
  likeCount: 42,
  likedByMe: false,
  commentCount: 3,
  createdAt: new Date('2026-12-01T00:00:00Z'),
  updatedAt: null,
  owner: {
      userId: 'user-1',
      displayName: 'Ada',
      profileImageUrl: null,
      followedByMe: false,
      followerCount: 0,
    },
  game: null,
  tags: [],
};

const games: Game[] = [
  { id: 1, name: 'Elden Ring', coverUrl: null },
  { id: 2, name: 'Hades II', coverUrl: 'https://cdn/hades.png' },
];

type EditForm = FormGroup<{
  title: FormGroup['controls']['title'];
  description: FormGroup['controls']['description'];
  visibility: FormGroup['controls']['visibility'];
  gameId: FormGroup['controls']['gameId'];
}>;

describe('EditVideoPageComponent', () => {
  let fixture: ComponentFixture<EditVideoPageComponent>;
  let updateVideo: ReturnType<typeof vi.fn<VideosFacade['updateVideo']>>;
  let replaceThumbnail: ReturnType<typeof vi.fn<VideosFacade['replaceThumbnail']>>;

  beforeEach(async () => {
    updateVideo = vi.fn<VideosFacade['updateVideo']>().mockResolvedValue(detail);
    replaceThumbnail = vi.fn<VideosFacade['replaceThumbnail']>().mockResolvedValue(detail);

    const videos = {
      detail: signal<VideoDetails | null>(detail),
      detailLoading: signal(false),
      detailError: signal<string | null>(null),
      loadDetail: vi.fn<VideosFacade['loadDetail']>().mockResolvedValue(undefined),
      updateVideo,
      replaceThumbnail,
    };

    const catalog = {
      games: signal<readonly Game[]>(games),
      load: vi.fn<GamesFacade['load']>().mockResolvedValue(undefined),
    };

    await TestBed.configureTestingModule({
      imports: [EditVideoPageComponent],
      providers: [
        provideRouter([]),
        { provide: VideosFacade, useValue: videos },
        { provide: GamesFacade, useValue: catalog },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(EditVideoPageComponent);
    fixture.componentRef.setInput('publicId', 'video-1');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  });

  function form(): EditForm {
    return (fixture.componentInstance as unknown as { form: EditForm }).form;
  }

  function buttonWithText(text: string): HTMLButtonElement | undefined {
    return Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button'),
    ).find((button) => button.textContent?.includes(text));
  }

  it('renders preview stats and initializes the form from the clip', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('1.2K');
    expect(form().controls.title.value).toBe('Original title');
    expect(form().controls.description.value).toBe('Original description');
    expect(form().controls.visibility.value).toBe('public');
  });

  it('switches visibility via the segmented control and updates the hint', () => {
    buttonWithText('Private')?.click();
    fixture.detectChanges();

    expect(form().controls.visibility.value).toBe('private');
    expect(form().controls.visibility.dirty).toBe(true);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain(
      'Only you can see this clip',
    );
  });

  it('selects a game chip and filters chips by search text', () => {
    buttonWithText('Hades II')?.click();

    expect(form().controls.gameId.value).toBe(2);

    const search = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(
      '#edit-game-search',
    );
    search!.value = 'elden';
    search!.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(buttonWithText('Hades II')).toBeUndefined();
    expect(buttonWithText('Elden Ring')).toBeDefined();
  });

  it('saves trimmed values with an empty description as null', async () => {
    form().setValue({
      title: '  New title  ',
      description: '   ',
      visibility: 'private',
      gameId: 2,
    });

    const component = fixture.componentInstance as unknown as {
      save: () => Promise<void>;
    };
    await component.save();

    expect(updateVideo).toHaveBeenCalledWith('video-1', {
      title: 'New title',
      description: null,
      visibility: 'private',
      gameId: 2,
    });
  });

  it('renders thumbnail replace and capture controls', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('Thumbnail');
    expect(text).toContain('Replace image');
    expect(text).toContain('Capture frame');
  });

  it('uploads a chosen thumbnail image', async () => {
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(
      'input[type="file"]',
    )!;
    const file = new File(['jpeg-bytes'], 'poster.jpg', { type: 'image/jpeg' });

    Object.defineProperty(input, 'files', {
      configurable: true,
      value: { item: (index: number) => (index === 0 ? file : null), length: 1 },
    });
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(replaceThumbnail).toHaveBeenCalledWith('video-1', file);
  });
});
