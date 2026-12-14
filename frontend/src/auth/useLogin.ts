import { useMutation, useQueryClient } from '@tanstack/react-query'
import { apiRequest } from '@/api/client'
import type { LoginRequest, LoginResponse } from '@/api/types'
import { session } from '@/auth/session'

export function useLogin() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (credentials: LoginRequest) =>
      (await apiRequest<LoginResponse>('/auth/login', { method: 'POST', body: credentials, anonymous: true })).data,
    onSuccess: (response) => {
      // A new user must never see the previous user's cached claims.
      queryClient.clear()
      session.start({ token: response.accessToken, expiresAt: response.expiresAt, user: response.user })
    },
  })
}
