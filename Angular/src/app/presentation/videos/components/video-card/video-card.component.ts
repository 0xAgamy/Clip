import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  input,
  signal,
  untracked,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { VideoSummary } from '@domain/videos/video-summary';
import { formatCount, formatDate, formatDuration, formatRelativeDate } from '../../video-format';

@Component({
  selector: 'app-video-card',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a
      [routerLink]="['/videos', video().publicId]"
      class="group flex h-full flex-col overflow-hidden rounded-2xl bg-[#1e2638] ring-1 ring-white/5 transition duration-300 hover:-translate-y-1.5 hover:shadow-2xl hover:shadow-indigo-500/10 hover:ring-indigo-400/40"
    >
      <div class="relative aspect-video overflow-hidden bg-[#131a29]">
        @if (video().thumbnailUrl) {
          <img
            class="h-full w-full object-cover transition duration-700 ease-out group-hover:scale-110"
            [src]="video().thumbnailUrl"
            [alt]="video().title"
            loading="lazy"
          />
        } @else {
          <span class="flex h-full items-center justify-center text-gray-600">
            <span class="material-icons text-4xl">movie</span>
          </span>
        }

        <div
          class="absolute inset-0 bg-gradient-to-t from-[#0b1020] via-[#0b1020]/20 to-transparent"
        ></div>

        <span
          class="absolute bottom-2 right-2 rounded bg-black/70 px-1.5 py-0.5 text-xs font-medium text-white"
        >
          {{ duration() }}
        </span>

        <span class="absolute inset-0 flex items-center justify-center">
          <span
            class="flex h-12 w-12 items-center justify-center rounded-full bg-white/10 text-white opacity-0 ring-1 ring-white/30 backdrop-blur-md transition duration-300 group-hover:bg-indigo-500 group-hover:opacity-100"
          >
            <span class="material-icons">play_arrow</span>
          </span>
        </span>
      </div>

      <div class="flex flex-1 flex-col gap-2.5 p-3.5">
        <h2
          class="line-clamp-2 text-sm font-semibold leading-snug text-white transition-colors group-hover:text-indigo-300"
        >
          {{ video().title }}
        </h2>

        <div class="mt-auto flex items-center gap-2 text-xs text-gray-400">
          @if (hasAvatar()) {
            <img
              [src]="video().ownerProfileImageUrl"
              [alt]="video().ownerDisplayName + ' avatar'"
              class="h-7 w-7 flex-none rounded-full object-cover"
              loading="lazy"
              (error)="imageFailed.set(true)"
            />
          } @else {
            <span
              class="flex h-7 w-7 flex-none items-center justify-center rounded-full bg-indigo-500/20 text-[11px] font-bold uppercase text-indigo-300"
              aria-hidden="true"
            >
              {{ initial() }}
            </span>
          }
          <span class="truncate">{{ video().ownerDisplayName }}</span>
          <span class="ml-auto flex-none" [title]="createdTitle()">{{ created() }}</span>
        </div>

        <div class="flex items-center gap-3 text-xs text-gray-500">
          <span class="inline-flex items-center gap-1">
            <span class="material-icons text-[13px]" aria-hidden="true">visibility</span>
            {{ views() }}
          </span>
          <span class="inline-flex items-center gap-1">
            <span class="material-icons text-[13px]" aria-hidden="true">favorite_border</span>
            {{ likes() }}
          </span>
          <span class="inline-flex items-center gap-1">
            <span class="material-icons text-[13px]" aria-hidden="true">chat_bubble_outline</span>
            {{ comments() }}
          </span>
        </div>
      </div>
    </a>
  `,
})
export class VideoCardComponent {
  readonly video = input.required<VideoSummary>();

  protected readonly duration = computed(() => formatDuration(this.video().durationSeconds));
  protected readonly created = computed(() => formatRelativeDate(this.video().createdAt));
  protected readonly createdTitle = computed(() => formatDate(this.video().createdAt));
  protected readonly views = computed(() => formatCount(this.video().viewCount));
  protected readonly likes = computed(() => formatCount(this.video().likeCount));
  protected readonly comments = computed(() => formatCount(this.video().commentCount));
  protected readonly initial = computed(() => this.video().ownerDisplayName.charAt(0) || '?');
  protected readonly imageFailed = signal(false);
  private trackedAvatarUrl: string | null | undefined;
  protected readonly hasAvatar = computed(
    () => this.video().ownerProfileImageUrl !== null && !this.imageFailed(),
  );

  constructor() {
    effect(() => {
      // A recycled card with a new owner gets a fresh avatar load attempt.
      const url = this.video().ownerProfileImageUrl;

      if (url !== this.trackedAvatarUrl) {
        this.trackedAvatarUrl = url;
        untracked(() => this.imageFailed.set(false));
      }
    });
  }
}
