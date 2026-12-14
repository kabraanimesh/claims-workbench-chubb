/** Only same-app paths: an absolute or protocol-relative URL here would be an open redirect. */
export function safeReturnTo(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/claims'
}
