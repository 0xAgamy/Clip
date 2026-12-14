import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { VideoSummary } from '@domain/videos/video-summary';
import { VideoCardComponent } from './video-card.component';

function summary(overrides: Partial<VideoSummary> = {}): VideoSummary {
  return {
    publicId: 'video-1',
    title: 'Clip',
    thumbnailUrl: 'https://cdn/thumb.jpg',
    durationSeconds: 30,
    viewCount: 1,
    likeCount: 2,
    commentCount: 3,
    createdAt: new Date('2026-12-01T00:00:00Z'),
    visibility: 'public',
    ownerDisplayName: 'Grace',
    ownerProfileImageUrl: null,
    ...overrides,
  };
}

describe('VideoCardComponent', () => {
  let fixture: ComponentFixture<VideoCardComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [VideoCardComponent],
      providers: [provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(VideoCardComponent);
  });

  it('shows the owner initial when there is no avatar', () => {
    fixture.componentRef.setInput('video', summary());
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;

    // The only image is the thumbnail; the owner chip falls back to an initial.
    expect(root.querySelectorAll('img')).toHaveLength(1);
    expect(root.textContent).toContain('G');
  });

  it('shows the owner avatar when a profile image URL is present', () => {
    fixture.componentRef.setInput(
      'video',
      summary({ ownerProfileImageUrl: 'https://img/grace.png' }),
    );
    fixture.detectChanges();

    const images = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLImageElement>('img'),
    );

    expect(images.map((image) => image.getAttribute('src'))).toContain('https://img/grace.png');
  });
});
