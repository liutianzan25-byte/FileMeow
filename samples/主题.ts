export type ThemeName = 'dark' | 'light';

export interface Token {
  name: string;
  value: string;
  role: 'background' | 'surface' | 'text' | 'accent' | 'semantic';
}

export const TOKENS: Record<ThemeName, Token[]> = {
  dark: [
    { name: 'bg', value: '#101317', role: 'background' },
    { name: 'surface', value: '#161a1f', role: 'surface' },
    { name: 'accent', value: '#38d9c0', role: 'accent' },
  ],
  light: [
    { name: 'bg', value: '#f4f6f8', role: 'background' },
    { name: 'surface', value: '#ffffff', role: 'surface' },
    { name: 'accent', value: '#0f9e8c', role: 'accent' },
  ],
};

export function contrast(a: string, b: string): number {
  const lum = (hex: string) => {
    const n = parseInt(hex.slice(1), 16);
    const c = [(n >> 16) & 255, (n >> 8) & 255, n & 255].map((v) => {
      const s = v / 255;
      return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
  };
  const [x, y] = [lum(a), lum(b)].sort((m, n) => n - m);
  return (x + 0.05) / (y + 0.05);
}
