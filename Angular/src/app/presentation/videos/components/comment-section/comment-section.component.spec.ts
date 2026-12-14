import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { VideosFacade } from '@application/videos/videos.facade';
import { AuthUser } from '@domain/auth/auth-user';
import { PagedResult } from '@domain/common/paged-result';
import { VideoComment } from '@domain/videos/video-engagement';
import { CommentSectionComponent } from './comment-section.component';

function authUser(id: string): AuthUser {
  return {
    id,
    displayName: 'Ada',
    email: 'ada@example.com',
    roles: ['USER'],
    profileImageUrl: null,
  };
}

function comment(authorId: string): VideoComment {
  return {
    id: 3,
    content: 'Hello!',
    createdAt: new Date('2026-12-01T00:00:00Z'),
    updatedAt: null,
    author: { userId: authorId, displayName: 'Grace', profileImageUrl: null },
  };
}

describe('CommentSectionComponent', () => {
  let fixture: ComponentFixture<CommentSectionComponent>;
  let videos: {
    comments: ReturnType<typeof signal<PagedResult<VideoComment> | null>>;
    commentsLoading: ReturnType<typeof signal<boolean>>;
    commentsError: ReturnType<typeof signal<string | null>>;
    commentsHasMore: ReturnType<typeof signal<boolean>>;
    createComment: ReturnType<typeof vi.fn<VideosFacade['createComment']>>;
    updateComment: ReturnType<typeof vi.fn<VideosFacade['updateComment']>>;
    deleteComment: ReturnType<typeof vi.fn<VideosFacade['deleteComment']>>;
    loadMoreComments: ReturnType<typeof vi.fn<VideosFacade['loadMoreComments']>>;
    loadComments: ReturnType<typeof vi.fn<VideosFacade['loadComments']>>;
  };
  let user: ReturnType<typeof signal<AuthUser | null>>;

  beforeEach(async () => {
    videos = {
      comments: signal<PagedResult<VideoComment> | null>({
        items: [],
        page: 1,
        pageSize: 20,
        totalCount: 0,
        totalPages: 1,
      }),
      commentsLoading: signal(false),
      commentsError: signal<string | null>(null),
      commentsHasMore: signal(false),
      createComment: vi.fn<VideosFacade['createComment']>(),
      updateComment: vi.fn<VideosFacade['updateComment']>(),
      deleteComment: vi.fn<VideosFacade['deleteComment']>(),
      loadMoreComments: vi.fn<VideosFacade['loadMoreComments']>(),
      loadComments: vi.fn<VideosFacade['loadComments']>(),
    };
    user = signal<AuthUser | null>(null);

    const auth = {
      user,
      isAuthenticated: () => user() !== null,
    };

    await TestBed.configureTestingModule({
      imports: [CommentSectionComponent],
      providers: [
        provideRouter([]),
        { provide: VideosFacade, useValue: videos },
        { provide: AuthFacade, useValue: auth },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CommentSectionComponent);
    fixture.componentRef.setInput('publicId', 'video-1');
    fixture.componentRef.setInput('videoOwnerId', 'owner-1');
  });

  it('prompts anonymous visitors to sign in instead of showing a composer', () => {
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('Sign in');
    expect(fixture.nativeElement.querySelector('textarea')).toBeNull();
  });

  it('posts a trimmed comment for a signed-in user', async () => {
    user.set(authUser('user-9'));
    videos.createComment.mockResolvedValue(comment('user-9'));
    fixture.detectChanges();

    const component = fixture.componentInstance as unknown as {
      draft: ReturnType<typeof signal<string>>;
    };
    component.draft.set('  Nice timing!  ');
    fixture.detectChanges();

    const submitButton = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button'),
    ).find((button) => button.textContent?.trim().startsWith('Comment'));
    submitButton!.click();
    await fixture.whenStable();

    expect(videos.createComment).toHaveBeenCalledWith('video-1', 'Nice timing!');
  });

  it('allows only the author to edit and the video owner to delete', () => {
    user.set(authUser('owner-1'));
    videos.comments.set({
      items: [comment('user-2')],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    });
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('Delete');
    expect(text).not.toContain('Edit');
  });
});
