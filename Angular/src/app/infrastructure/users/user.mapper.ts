import { UserProfile } from '@domain/users/user-profile';
import { UserSession } from '@domain/users/user-session';
import { CurrentUserProfileContract, UserSessionContract } from './contracts/user.contracts';

export function toUserProfile(contract: CurrentUserProfileContract): UserProfile {
  return {
    userId: contract.userId,
    displayName: contract.displayName,
    email: contract.email,
    bio: contract.bio,
    profileImageUrl: contract.profileImageUrl,
    createdAt: new Date(contract.createdAt),
    roles: contract.roles,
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
