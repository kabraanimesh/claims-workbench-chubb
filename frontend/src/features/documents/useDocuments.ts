import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useRef, useState } from 'react'
import { apiGet, apiUpload, ApiError } from '@/api/client'
import { queryKeys } from '@/api/queryKeys'
import type { ClaimDocument, DocumentCategory, DocumentLink } from '@/api/types'
import { checkUpload } from '@/features/documents/uploadRules'

export function useDocuments(claimId: string, category: DocumentCategory | null) {
  return useQuery({
    queryKey: queryKeys.claimDocumentList(claimId, category),
    queryFn: ({ signal }) => apiGet<ClaimDocument[]>(`/claims/${claimId}/documents${category ? `?category=${category}` : ''}`, signal),
    staleTime: 15_000,
  })
}

/** A short-lived link to the file (it expires after five minutes, so fetch it when the user asks). */
export function getDocumentLink(documentId: string, inline: boolean): Promise<DocumentLink> {
  return apiGet<DocumentLink>(`/documents/${documentId}/link?inline=${inline}`)
}

export type UploadState = 'uploading' | 'done' | 'failed'

export interface UploadItem {
  id: string
  file: File
  category: DocumentCategory
  /** Kept for retries, so a retry after a lost response can't store the file twice. */
  idempotencyKey: string
  progress: number
  state: UploadState
  error: string | null
  /** False when sending the same file again would fail the same way (wrong type, too large). */
  retryable: boolean
}

/** Uploads in flight for one claim, with progress, cancel and retry. Successful ones refresh the list. */
export function useUploads(claimId: string) {
  const queryClient = useQueryClient()
  const [items, setItems] = useState<UploadItem[]>([])
  const controllers = useRef(new Map<string, AbortController>())

  const update = useCallback((id: string, changes: Partial<UploadItem>) => {
    setItems((current) => current.map((item) => (item.id === id ? { ...item, ...changes } : item)))
  }, [])

  const run = useCallback(
    async (item: UploadItem) => {
      const controller = new AbortController()
      controllers.current.set(item.id, controller)
      update(item.id, { state: 'uploading', progress: 0, error: null, retryable: false })
      const form = new FormData()
      form.append('file', item.file)
      form.append('category', item.category)
      try {
        await apiUpload<ClaimDocument>(`/claims/${claimId}/documents`, form, {
          idempotencyKey: item.idempotencyKey,
          signal: controller.signal,
          onProgress: (progress) => update(item.id, { progress }),
        })
        update(item.id, { state: 'done', progress: 1 })
        await Promise.all([
          queryClient.invalidateQueries({ queryKey: queryKeys.claimDocuments(claimId) }),
          queryClient.invalidateQueries({ queryKey: queryKeys.claimTimeline(claimId) }),
        ])
      } catch (error) {
        const cancelled = error instanceof DOMException && error.name === 'AbortError'
        const message = cancelled
          ? 'Cancelled.'
          : error instanceof ApiError
            ? (Object.values(error.fieldErrors)[0]?.[0] ?? error.message)
            : 'The upload failed.'
        const retryable = cancelled || !(error instanceof ApiError) || error.isTransient
        update(item.id, { state: 'failed', error: message, retryable })
      } finally {
        controllers.current.delete(item.id)
      }
    },
    [claimId, queryClient, update],
  )

  const add = useCallback(
    (files: File[], category: DocumentCategory) => {
      const added = files.map<UploadItem>((file) => {
        const problem = checkUpload(file)
        return {
          id: crypto.randomUUID(),
          file,
          category,
          idempotencyKey: crypto.randomUUID(),
          progress: 0,
          state: problem ? 'failed' : 'uploading',
          error: problem,
          retryable: false,
        }
      })
      setItems((current) => [...added, ...current])
      for (const item of added) if (item.state === 'uploading') void run(item)
    },
    [run],
  )

  const retry = useCallback((item: UploadItem) => void run(item), [run])
  const cancel = useCallback((id: string) => controllers.current.get(id)?.abort(), [])
  const dismiss = useCallback((id: string) => setItems((current) => current.filter((item) => item.id !== id)), [])

  return { items, add, retry, cancel, dismiss }
}
