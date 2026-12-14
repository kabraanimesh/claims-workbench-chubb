import Clear from '@mui/icons-material/Clear'
import Search from '@mui/icons-material/Search'
import Button from '@mui/material/Button'
import FormControl from '@mui/material/FormControl'
import IconButton from '@mui/material/IconButton'
import InputAdornment from '@mui/material/InputAdornment'
import InputLabel from '@mui/material/InputLabel'
import MenuItem from '@mui/material/MenuItem'
import Select from '@mui/material/Select'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import { useEffect, useRef, useState } from 'react'
import { lineOfBusinessLabels, priorityLabels, slaLabels, statusLabels } from '@/components/labels'
import {
  type CaseloadParams,
  DEFAULT_PARAMS,
  hasFilters,
  LINES_OF_BUSINESS,
  PRIORITIES,
  SLA_STATES,
  STATUSES,
} from '@/features/caseload/caseloadParams'

interface CaseloadFiltersProps {
  params: CaseloadParams
  onChange: (changes: Partial<CaseloadParams>, options?: { replace?: boolean }) => void
}

const SEARCH_DEBOUNCE_MS = 300

export function CaseloadFilters({ params, onChange }: CaseloadFiltersProps) {
  return (
    <Stack direction="row" spacing={1.5} useFlexGap sx={{ flexWrap: 'wrap', alignItems: 'center', mb: 2 }}>
      <SearchField value={params.q} onSearch={(q) => onChange({ q }, { replace: true })} />
      <MultiSelect
        label="Status"
        options={STATUSES}
        labels={statusLabels}
        value={params.status}
        onChange={(status) => onChange({ status })}
      />
      <MultiSelect
        label="Priority"
        options={PRIORITIES}
        labels={priorityLabels}
        value={params.priority}
        onChange={(priority) => onChange({ priority })}
      />
      <SingleSelect
        label="Line of business"
        options={LINES_OF_BUSINESS}
        labels={lineOfBusinessLabels}
        value={params.lineOfBusiness}
        onChange={(lineOfBusiness) => onChange({ lineOfBusiness })}
      />
      <SingleSelect label="SLA" options={SLA_STATES} labels={slaLabels} value={params.sla} onChange={(sla) => onChange({ sla })} />
      {hasFilters(params) && (
        <Button
          onClick={() =>
            onChange({
              status: DEFAULT_PARAMS.status,
              priority: DEFAULT_PARAMS.priority,
              lineOfBusiness: null,
              sla: null,
              q: '',
            })
          }
        >
          Clear filters
        </Button>
      )}
    </Stack>
  )
}

/** Types freely, searches after a pause; follows the URL when it changes elsewhere (Back, Clear filters). */
function SearchField({ value, onSearch }: { value: string; onSearch: (q: string) => void }) {
  const [text, setText] = useState(value)
  const lastSent = useRef(value)

  useEffect(() => {
    if (value !== lastSent.current) {
      lastSent.current = value
      setText(value)
    }
  }, [value])

  useEffect(() => {
    const q = text.trim()
    if (q === lastSent.current) return
    const timer = setTimeout(() => {
      lastSent.current = q
      onSearch(q)
    }, SEARCH_DEBOUNCE_MS)
    return () => clearTimeout(timer)
  }, [text, onSearch])

  return (
    <TextField
      placeholder="Claim no., policy no. or policyholder"
      value={text}
      onChange={(event) => setText(event.target.value)}
      sx={{ width: 360 }}
      slotProps={{
        htmlInput: { 'aria-label': 'Search claims', maxLength: 100 },
        input: {
          startAdornment: (
            <InputAdornment position="start">
              <Search fontSize="small" />
            </InputAdornment>
          ),
          endAdornment: text && (
            <InputAdornment position="end">
              <IconButton size="small" aria-label="Clear search" onClick={() => setText('')}>
                <Clear fontSize="small" />
              </IconButton>
            </InputAdornment>
          ),
        },
      }}
    />
  )
}

interface MultiSelectProps<T extends string> {
  label: string
  options: T[]
  labels: Record<T, string>
  value: T[]
  onChange: (value: T[]) => void
}

function MultiSelect<T extends string>({ label, options, labels, value, onChange }: MultiSelectProps<T>) {
  const id = `filter-${label.toLowerCase().replace(/\s+/g, '-')}`
  return (
    <FormControl size="small" sx={{ minWidth: 150 }}>
      <InputLabel id={`${id}-label`}>{label}</InputLabel>
      <Select<T[]>
        labelId={`${id}-label`}
        label={label}
        multiple
        value={value}
        onChange={(event) => {
          const selected = event.target.value
          onChange(typeof selected === 'string' ? (selected.split(',') as T[]) : selected)
        }}
        renderValue={(selected) => (selected.length === 1 ? labels[selected[0] as T] : `${selected.length} selected`)}
      >
        {options.map((option) => (
          <MenuItem key={option} value={option}>
            {labels[option]}
          </MenuItem>
        ))}
      </Select>
    </FormControl>
  )
}

interface SingleSelectProps<T extends string> {
  label: string
  options: T[]
  labels: Record<T, string>
  value: T | null
  onChange: (value: T | null) => void
}

const ANY = '__any'

function SingleSelect<T extends string>({ label, options, labels, value, onChange }: SingleSelectProps<T>) {
  const id = `filter-${label.toLowerCase().replace(/\s+/g, '-')}`
  return (
    <FormControl size="small" sx={{ minWidth: 150 }}>
      <InputLabel id={`${id}-label`}>{label}</InputLabel>
      <Select
        labelId={`${id}-label`}
        label={label}
        value={value ?? ANY}
        onChange={(event) => onChange(event.target.value === ANY ? null : (event.target.value as T))}
      >
        <MenuItem value={ANY}>Any</MenuItem>
        {options.map((option) => (
          <MenuItem key={option} value={option}>
            {labels[option]}
          </MenuItem>
        ))}
      </Select>
    </FormControl>
  )
}
