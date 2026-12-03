export interface DeviceInfo {
  readonly id: string;
  readonly name: string;
  readonly type: string;
}

export abstract class DeviceIdentity {
  abstract get(): DeviceInfo;
}
