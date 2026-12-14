import HourglassTop from '@mui/icons-material/HourglassTop'
import Link from '@mui/material/Link'
import Stack from '@mui/material/Stack'
import Tooltip from '@mui/material/Tooltip'
import {
  DataGrid,
  type GridColDef,
  type GridPaginationModel,
  type GridSortModel,
} from '@mui/x-data-grid'
import { useMemo } from 'react'
import { Link as RouterLink, useLocation, useNavigate } from 'react-router'
import type { CaseloadPage, CaseloadSortField, ClaimListItem } from '@/api/types'
import { LineOfBusinessIcon } from '@/components/LineOfBusinessIcon'
import { pendingWithLabels } from '@/components/labels'
import { PriorityChip } from '@/components/PriorityChip'
import { SlaBadge } from '@/components/SlaBadge'
import { StatusChip } from '@/components/StatusChip'
import { type CaseloadParams, PAGE_SIZES } from '@/features/caseload/caseloadParams'
import { daysSince, formatDateTime, formatMoney, formatRelative } from '@/lib/format'

// Grid column → the API's sort field. Columns not listed here are not sortable on the server.
const sortFields: Partial<Record<string, CaseloadSortField>> = {
  claimNumber: 'ClaimNumber',
  status: 'Status',
  priority: 'Priority',
  reportedAt: 'ReportedAt',
  slaDueAt: 'SlaDueAt',
  outstanding: 'Outstanding',
  updatedAt: 'UpdatedAt',
}

/** Passed to the claim page so its back link returns to this list as the user left it. */
interface FromCaseload {
  caseloadSearch: string
}

function columns(now: number, fromCaseload: FromCaseload): GridColDef<ClaimListItem>[] {
  const defs: GridColDef<ClaimListItem>[] = [
    {
      field: 'claimNumber',
      headerName: 'Claim no.',
      width: 160,
      renderCell: ({ row }) => (
        // A real link: keyboard reachable, opens in a new tab with Ctrl/middle click.
        <Link component={RouterLink} to={`/claims/${row.id}`} state={fromCaseload} underline="hover" sx={{ fontWeight: 600 }} onClick={(event) => event.stopPropagation()}>
          {row.claimNumber}
        </Link>
      ),
    },
    {
      field: 'lineOfBusiness',
      headerName: 'LOB',
      width: 56,
      sortable: false,
      align: 'center',
      headerAlign: 'center',
      renderCell: ({ row }) => <LineOfBusinessIcon lineOfBusiness={row.lineOfBusiness} />,
    },
    {
      field: 'policyholderName',
      headerName: 'Policyholder',
      flex: 1,
      minWidth: 180,
      sortable: false,
      renderCell: ({ row }) => (
        <Tooltip title={row.insuredItem ?? ''} placement="bottom-start" describeChild>
          <span>{row.policyholderName}</span>
        </Tooltip>
      ),
    },
    {
      field: 'status',
      headerName: 'Status',
      width: 170,
      renderCell: ({ row }) => (
        <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center', height: '100%' }}>
          <StatusChip status={row.status} />
          {row.hasPendingReserve && (
            <Tooltip title="Reserve change awaiting supervisor approval">
              <HourglassTop fontSize="small" color="warning" titleAccess="Reserve change awaiting supervisor approval" />
            </Tooltip>
          )}
        </Stack>
      ),
    },
    {
      field: 'pendingWith',
      headerName: 'Pending with',
      width: 120,
      sortable: false,
      valueFormatter: (_value, row) => pendingWithLabels[row.pendingWith],
    },
    {
      field: 'priority',
      headerName: 'Priority',
      width: 100,
      renderCell: ({ row }) => <PriorityChip priority={row.priority} />,
    },
    {
      field: 'reportedAt',
      headerName: 'Days open',
      width: 100,
      type: 'number',
      valueGetter: (_value, row) => daysSince(row.reportedAt, now),
    },
    {
      field: 'slaDueAt',
      headerName: 'Next action due',
      width: 150,
      renderCell: ({ row }) => <SlaBadge state={row.slaState} dueAt={row.slaDueAt} now={now} />,
    },
    {
      field: 'outstanding',
      headerName: 'Outstanding',
      width: 130,
      align: 'right',
      headerAlign: 'right',
      valueGetter: (_value, row) => formatMoney(row.outstanding),
    },
    {
      field: 'updatedAt',
      headerName: 'Last activity',
      width: 120,
      renderCell: ({ row }) => (
        <Tooltip title={formatDateTime(row.updatedAt)} describeChild>
          <span>{formatRelative(row.updatedAt, now)}</span>
        </Tooltip>
      ),
    },
  ]
  return defs.map((column) => ({ ...column, sortable: column.sortable ?? column.field in sortFields }))
}

interface CaseloadGridProps {
  data: CaseloadPage | undefined
  /** When the data was fetched: relative times and SLA countdowns all count from it. */
  fetchedAt: number
  loading: boolean
  params: CaseloadParams
  onChange: (changes: Partial<CaseloadParams>) => void
}

export function CaseloadGrid({ data, fetchedAt, loading, params, onChange }: CaseloadGridProps) {
  const navigate = useNavigate()
  const location = useLocation()
  const fromCaseload = useMemo(() => ({ caseloadSearch: location.search }), [location.search])
  const columnDefs = useMemo(() => columns(fetchedAt, fromCaseload), [fetchedAt, fromCaseload])

  const sortColumn = Object.entries(sortFields).find(([, field]) => field === params.sortBy)?.[0]
  const sortModel: GridSortModel = sortColumn ? [{ field: sortColumn, sort: params.sortDirection === 'Asc' ? 'asc' : 'desc' }] : []
  const paginationModel: GridPaginationModel = { page: params.page - 1, pageSize: params.pageSize }

  return (
    <DataGrid
      aria-label="Claims"
      rows={data?.items ?? []}
      rowCount={data?.totalCount ?? 0}
      columns={columnDefs}
      loading={loading}
      density="compact"
      disableColumnMenu
      disableColumnFilter
      disableRowSelectionOnClick
      // jsdom has no layout, so virtualization would render no rows in component tests.
      disableVirtualization={import.meta.env.MODE === 'test'}
      sortingMode="server"
      sortingOrder={['asc', 'desc']}
      sortModel={sortModel}
      onSortModelChange={(model) => {
        const [first] = model
        const field = first ? sortFields[first.field] : undefined
        if (first && field) onChange({ sortBy: field, sortDirection: first.sort === 'desc' ? 'Desc' : 'Asc' })
      }}
      paginationMode="server"
      paginationModel={paginationModel}
      pageSizeOptions={PAGE_SIZES}
      onPaginationModelChange={(model) => {
        if (model.pageSize !== params.pageSize) onChange({ pageSize: model.pageSize })
        else onChange({ page: model.page + 1 })
      }}
      onRowClick={({ row }) => navigate(`/claims/${row.id}`, { state: fromCaseload })}
      onCellKeyDown={({ row }, event) => {
        if (event.key === 'Enter') navigate(`/claims/${row.id}`, { state: fromCaseload })
      }}
      slotProps={{ loadingOverlay: { variant: 'linear-progress', noRowsVariant: 'skeleton' } }}
      sx={{ bgcolor: 'background.paper', '& .MuiDataGrid-row': { cursor: 'pointer' } }}
    />
  )
}
