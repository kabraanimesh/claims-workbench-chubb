// Mirrors the API's allow-list (DocumentRules) so obvious mistakes are caught before a 20 MB upload starts.
// The server still checks everything, including that the contents match the extension.

export const MAX_UPLOAD_BYTES = 20 * 1024 * 1024

export const ACCEPTED_EXTENSIONS = ['.jpg', '.jpeg', '.png', '.webp', '.pdf', '.docx', '.xlsx', '.txt', '.eml'] as const

/** For the file picker's accept attribute. */
export const ACCEPT_ATTRIBUTE = ACCEPTED_EXTENSIONS.join(',')

/** Why this file can't be uploaded, or null when it may be. */
export function checkUpload(file: { name: string; size: number }): string | null {
  const dot = file.name.lastIndexOf('.')
  const extension = dot >= 0 ? file.name.slice(dot).toLowerCase() : ''
  if (!(ACCEPTED_EXTENSIONS as readonly string[]).includes(extension)) {
    return `That file type isn't accepted. Use ${ACCEPTED_EXTENSIONS.map((e) => e.slice(1)).join(', ')}.`
  }
  if (file.size === 0) return 'The file is empty.'
  if (file.size > MAX_UPLOAD_BYTES) return 'Files are limited to 20 MB.'
  return null
}
