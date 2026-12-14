import { zodResolver } from '@hookform/resolvers/zod'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useForm } from 'react-hook-form'
import { Navigate, useSearchParams } from 'react-router'
import { z } from 'zod'
import { ApiError } from '@/api/client'
import { safeReturnTo } from '@/auth/returnTo'
import { session, useSession } from '@/auth/session'
import { useLogin } from '@/auth/useLogin'

const schema = z.object({
  username: z.string().trim().min(1, 'Enter your username'),
  password: z.string().min(1, 'Enter your password'),
})

type LoginForm = z.infer<typeof schema>

function loginErrorMessage(error: unknown): string {
  if (error instanceof ApiError && error.status === 401) return 'Username or password is incorrect.'
  return error instanceof Error ? error.message : 'Sign-in failed. Try again.'
}

export function LoginPage() {
  const current = useSession()
  const [searchParams] = useSearchParams()
  const returnTo = safeReturnTo(searchParams.get('returnTo'))
  const login = useLogin()
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<LoginForm>({ resolver: zodResolver(schema), defaultValues: { username: '', password: '' } })

  if (current) return <Navigate to={returnTo} replace />

  const expired = session.lastEndReason() === 'expired' && !login.isError

  return (
    <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', p: 2 }}>
      <Paper variant="outlined" sx={{ width: '100%', maxWidth: 380, p: 4 }}>
        <Typography variant="h1" component="h1" gutterBottom>
          Claims Workbench
        </Typography>
        <Typography color="text.secondary" sx={{ mb: 3 }}>
          Sign in to see your caseload.
        </Typography>

        <Box component="form" noValidate onSubmit={handleSubmit((values) => login.mutate(values))}>
          <Stack spacing={2}>
            {expired && <Alert severity="info">Your session expired. Sign in again to continue.</Alert>}
            {login.isError && <Alert severity="error">{loginErrorMessage(login.error)}</Alert>}
            <TextField
              label="Username"
              autoComplete="username"
              autoFocus
              fullWidth
              {...register('username')}
              error={Boolean(errors.username)}
              helperText={errors.username?.message}
            />
            <TextField
              label="Password"
              type="password"
              autoComplete="current-password"
              fullWidth
              {...register('password')}
              error={Boolean(errors.password)}
              helperText={errors.password?.message}
            />
            <Button type="submit" variant="contained" size="medium" loading={login.isPending}>
              Sign in
            </Button>
          </Stack>
        </Box>
      </Paper>
    </Box>
  )
}
