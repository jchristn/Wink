// Checks on home network addresses for the camera search.

function octets(text: string): number[] | null {
  const m = /^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})$/.exec(text.trim());
  const parts = m ? m.slice(1).map(Number) : [];
  return m && parts.every((n) => n <= 255) ? parts : null;
}

/** True for an IPv4 address that only exists on a home or office network. */
export function isPrivateIpv4(host: string | null | undefined): boolean {
  const o = octets(host || '');
  return !!o && (o[0] === 10 || (o[0] === 172 && o[1] >= 16 && o[1] <= 31) || (o[0] === 192 && o[1] === 168));
}

/** The network that most homes would have for an address: 192.168.1.20 gives 192.168.1.0/24. Null for other hosts. */
export function suggestNetwork(host: string | null | undefined): string | null {
  return isPrivateIpv4(host) ? octets(host!)!.slice(0, 3).join('.') + '.0/24' : null;
}

/** True for a network such as 192.168.1.0/24. */
export function isNetwork(value: string | null | undefined): boolean {
  const [address, bits, extra] = String(value || '').trim().split('/');
  return extra === undefined && !!octets(address) && /^\d{1,2}$/.test(bits || '') && Number(bits) >= 8 && Number(bits) <= 32;
}
