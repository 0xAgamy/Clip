import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { VideosFacade } from '@application/videos/videos.facade';
import { PagedResult } from '@domain/common/paged-result';
import { VideoSummary } from '@domain/videos/video-summary';
import { ManagePageComponent } from './manage-page.component';

function summary(publicId: string, overrides: Partial<VideoSummary> = {}): VideoSummary {
  return {
    publicId,
    title: `Clip ${publicId}`,
    thumbnailUrl: `https://cdn.test/${publicId}.jpg`,
    durationSeconds: 30,
    viewCount: 1200,
    likeCount: 42,
    commentCount: 3,
    createdAt: new Date('2026-12-01T00:00:00Z'),
    visibility: 'public',
    ownerDisplayName: 'Ada',
    ownerProfileImageUrl: null,
    ...overrides,
  };
}

describe('ManagePageComponent', () => {
  let fixture: ComponentFixture<ManagePageComponent>;
  let loadMine: ReturnType<typeof vi.fn<VideosFacade['loadMine']>>;
  let deleteVideo: ReturnType<typeof vi.fn<VideosFacade['deleteVideo']>>;

  beforeEach(async () => {
    loadMine = vi.fn<VideosFacade['loadMine']>().mockResolvedValue(undefined);
    deleteVideo = vi.fn<VideosFacade['deleteVideo']>().mockResolvedValue(undefined);

    const minePage: PagedResult<VideoSummary> = {
      items: [summary('a'), summary('b', { visibility: 'private', title: 'Secret clip' })],
      page: 1,
      pageSize: 12,
      totalCount: 20,
      totalPages: 2,
    };

    const videos = {
      mine: signal<PagedResult<VideoSummary> | null>(minePage),
      mineLoading: signal(false),
      mineError: signal<string | null>(null),
      loadMine,
      deleteVideo,
    };

    await TestBed.configureTestingModule({
      imports: [ManagePageComponent],
      providers: [provideRouter([]), { provide: VideosFacade, useValue: videos }],
    }).compileComponents();

    fixture = TestBed.createComponent(ManagePageComponent);
    fixture.detectChanges();
  });

  function buttonWithText(text: string): HTMLButtonElement | undefined {
    return Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button'),
    ).find((button) => button.textContent?.includes(text));
  }

  it('loads the first page with default filters', () => {
    expect(loadMine).toHaveBeenCalledWith(
      expect.objectContaining({ page: 1, pageSize: 12, sort: 'newest' }),
    );
  });

  it('renders rows with visibility and engagement stats', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('Clip a');
    expect(text).toContain('Secret clip');
    expect(text).toContain('Public');
    expect(text).toContain('Private');
    expect(text).toContain('1.2K');
    expect(text).toContain('Showing 2 of 20 clips');
  });

  it('reloads with the visibility filter when a pill is clicked', () => {
    loadMine.mockClear();

    buttonWithText('Private')?.click();

    expect(loadMine).toHaveBeenCalledWith(
      expect.objectContaining({ page: 1, visibility: 'private' }),
    );
  });

  it('reloads with the selected sort', () => {
    loadMine.mockClear();

    const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>(
      '#manage-sort',
    );
    select!.value = 'most-liked';
    select!.dispatchEvent(new Event('change'));

    expect(loadMine).toHaveBeenCalledWith(expect.objectContaining({ page: 1, sort: 'most-liked' }));
  });

  it('loads the next page in append mode', () => {
    loadMine.mockClear();

    buttonWithText('Load more clips')?.click();

    expect(loadMine).toHaveBeenCalledWith(expect.objectContaining({ page: 2 }), true);
  });

  it('confirms deletion before calling the facade', async () => {
    deleteVideo.mockClear();

    const deleteButtons = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button'),
    ).filter((button) => button.textContent?.includes('Delete'));
    deleteButtons[0]?.click();
    fixture.detectChanges();

    expect(deleteVideo).not.toHaveBeenCalled();

    buttonWithText('Confirm delete')?.click();
    await fixture.whenStable();

    expect(deleteVideo).toHaveBeenCalledWith('a');
  });
});
