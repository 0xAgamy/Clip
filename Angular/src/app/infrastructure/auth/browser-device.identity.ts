import { Injectable } from '@angular/core';
import { DeviceIdentity, DeviceInfo } from '@application/auth/ports/device-identity';

const DEVICE_ID_KEY = 'clips.device.id';

@Injectable({ providedIn: 'root' })
export class BrowserDeviceIdentity implements DeviceIdentity {
  private cachedId?: string;

  get(): DeviceInfo {
    this.cachedId ??= this.readOrCreateId();
    return {
      id: this.cachedId,
      name: describeDevice(),
      type: describeDeviceType(),
    };
  }

  private readOrCreateId(): string {
    const stored = this.storage?.getItem(DEVICE_ID_KEY);
    if (stored) {
      return stored;
    }

    const id = createUuid();
    try {
      this.storage?.setItem(DEVICE_ID_KEY, id);
    } catch {
      // Keep the generated ID in memory when storage is unavailable.
    }
    return id;
  }

  private get storage(): Storage | null {
    try {
      return typeof localStorage === 'undefined' ? null : localStorage;
    } catch {
      return null;
    }
  }
}

function createUuid(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }

  const bytes = new Uint8Array(16);
  if (typeof crypto !== 'undefined' && typeof crypto.getRandomValues === 'function') {
    crypto.getRandomValues(bytes);
  } else {
    for (let index = 0; index < bytes.length; index += 1) {
      bytes[index] = Math.floor(Math.random() * 256);
    }
  }

  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = [...bytes].map((byte) => byte.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

function describeDevice(): string {
  if (typeof navigator === 'undefined') {
    return 'Unknown browser';
  }

  return `${describeBrowser(navigator.userAgent)} on ${describePlatform(navigator.userAgent)}`;
}

function describeDeviceType(): string {
  if (typeof navigator === 'undefined') {
    return 'unknown';
  }

  const userAgent = navigator.userAgent;
  if (/ipad|tablet/i.test(userAgent)) {
    return 'tablet';
  }
  if (/mobi|android|iphone/i.test(userAgent)) {
    return 'mobile';
  }
  return 'desktop';
}

function describeBrowser(userAgent: string): string {
  if (/edg\//i.test(userAgent)) return 'Edge';
  if (/firefox\//i.test(userAgent)) return 'Firefox';
  if (/chrome\//i.test(userAgent)) return 'Chrome';
  if (/safari\//i.test(userAgent)) return 'Safari';
  return 'Browser';
}

function describePlatform(userAgent: string): string {
  if (/windows/i.test(userAgent)) return 'Windows';
  if (/mac os/i.test(userAgent)) return 'macOS';
  if (/android/i.test(userAgent)) return 'Android';
  if (/iphone|ipad|ios/i.test(userAgent)) return 'iOS';
  if (/linux/i.test(userAgent)) return 'Linux';
  return 'Unknown OS';
}
