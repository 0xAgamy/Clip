import { FollowResult, FollowStatus, FollowUser } from '@domain/users/user-follow';
import { UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';
import {
  CurrentUserProfileContract,
  FollowResultContract,
  FollowStatusContract,
  FollowUserContract,
  UserSessionContract,
} from './contracts/user.contracts';

export function toUserProfile(contract: CurrentUserProfileContract): UserProfile {
  return {
    userId: contract.userId,
    displayName: contract.displayName,
    email: contract.email,
    bio: contract.bio,
    profileImageUrl: contract.profileImageUrl,
    createdAt: new Date(contract.createdAt),
    roles: contract.roles,
    followerCount: contract.followerCount ?? 0,
    followingCount: contract.followingCount ?? 0,
  };
}

export function toUserSession(contract: UserSessionContract): UserSession {
  return {
    deviceId: contract.deviceId,
    deviceName: contract.deviceName,
    deviceType: contract.deviceType,
    createdAtUtc: new Date(contract.createdAtUtc),
    lastUsedAtUtc: new Date(contract.lastUsedAtUtc),
    expiresAtUtc: new Date(contract.expiresAtUtc),
    isCurrent: contract.isCurrent,
  };
}

export function toFollowResult(contract: FollowResultContract): FollowResult {
  return {
    following: contract.following,
    followerCount: contract.followerCount,
    followingCount: contract.followingCount,
  };
}

export function toFollowStatus(contract: FollowStatusContract): FollowStatus {
  return {
    following: contract.following,
    followerCount: contract.followerCount,
    followingCount: contract.followingCount,
  };
}

export function toFollowUser(contract: FollowUserContract): FollowUser {
  return {
    userId: contract.userId,
    displayName: contract.displayName,
    bio: contract.bio ?? null,
    profileImageUrl: contract.profileImageUrl ?? null,
    followedAt: new Date(contract.followedAt),
    followedByMe: contract.followedByMe ?? false,
  };
}
