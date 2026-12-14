import Box from '@mui/material/Box'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'
import type { ClaimDetail, InsuredItem } from '@/api/types'
import { lossCauseLabels, partyRoleLabels } from '@/components/labels'
import { NotesPanel } from '@/features/claim/NotesPanel'
import { formatAddress, formatDate, formatDateTime, formatMoney } from '@/lib/format'

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card variant="outlined" component="section" aria-label={title}>
      <CardContent>
        <Typography variant="h2" component="h2" gutterBottom>
          {title}
        </Typography>
        {children}
      </CardContent>
    </Card>
  )
}

/** Label/value pairs; empty values are left out rather than shown as blanks. */
function Facts({ items }: { items: [string, ReactNode][] }) {
  const shown = items.filter(([, value]) => value !== null && value !== undefined && value !== '')
  return (
    <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: 'max-content 1fr', columnGap: 2, rowGap: 0.75, m: 0 }}>
      {shown.map(([label, value]) => (
        <Box key={label} sx={{ display: 'contents' }}>
          <Typography component="dt" variant="body2" color="text.secondary">
            {label}
          </Typography>
          <Typography component="dd" variant="body2" sx={{ m: 0 }}>
            {value}
          </Typography>
        </Box>
      ))}
    </Box>
  )
}

function InsuredItemFacts({ item }: { item: InsuredItem }) {
  if (item.vehicle) {
    const v = item.vehicle
    return (
      <Facts
        items={[
          ['Vehicle', [v.year, v.make, v.model].filter(Boolean).join(' ') || item.description],
          ['Registration', v.registrationPlate],
          ['VIN', v.vin],
          ['Mileage', v.mileage === null ? null : `${v.mileage.toLocaleString('en-GB')} mi`],
        ]}
      />
    )
  }
  if (item.property) {
    const p = item.property
    return (
      <Facts
        items={[
          ['Property', item.description],
          ['Address', p.address ? formatAddress(p.address) : null],
          ['Construction', p.constructionType],
          ['Year built', p.yearBuilt],
          ['Bedrooms', p.bedrooms],
        ]}
      />
    )
  }
  return <Typography variant="body2">{item.description}</Typography>
}

export function OverviewTab({ claim, noteFocusRequest = 0 }: { claim: ClaimDetail; noteFocusRequest?: number }) {
  const { policy, policyholder, lossEvent } = claim

  return (
    <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' }, alignItems: 'start' }}>
      <Stack spacing={2}>
        <Section title="Loss">
          {lossEvent ? (
            <Stack spacing={1.5}>
              <Facts
                items={[
                  ['Occurred', formatDateTime(lossEvent.occurredAt)],
                  ['Cause', lossEvent.cause ? lossCauseLabels[lossEvent.cause] : null],
                  ['Location', formatAddress(lossEvent.location)],
                  ['Police reference', lossEvent.policeReportRef],
                  ['Reported', formatDateTime(claim.reportedAt)],
                  ['Source', `${claim.sourceSystem} · ${claim.externalReference}`],
                ]}
              />
              <Typography variant="body2" sx={{ whiteSpace: 'pre-line' }}>
                {lossEvent.description}
              </Typography>
            </Stack>
          ) : (
            <Typography variant="body2" color="text.secondary">
              No loss details recorded yet.
            </Typography>
          )}
        </Section>

        <Section title={claim.insuredItems.length === 1 ? 'Insured item' : 'Insured items'}>
          {claim.insuredItems.length === 0 ? (
            <Typography variant="body2" color="text.secondary">
              No insured item recorded.
            </Typography>
          ) : (
            <Stack spacing={2} divider={<Box sx={{ borderTop: 1, borderColor: 'divider' }} />}>
              {claim.insuredItems.map((item) => (
                <InsuredItemFacts key={item.id} item={item} />
              ))}
            </Stack>
          )}
        </Section>

        <Section title="Policyholder and parties">
          <Stack spacing={2}>
            <Facts
              items={[
                ['Policyholder', `${policyholder.fullName}${policyholder.kind === 'Company' ? ' (company)' : ''}`],
                ['Email', policyholder.email],
                ['Phone', policyholder.phone],
                ['Address', formatAddress(policyholder.address)],
              ]}
            />
            {claim.parties.length > 0 && (
              <Table size="small" aria-label="Parties">
                <TableHead>
                  <TableRow>
                    <TableCell>Role</TableCell>
                    <TableCell>Name</TableCell>
                    <TableCell>Contact</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {claim.parties.map((party) => (
                    <TableRow key={party.id}>
                      <TableCell>{partyRoleLabels[party.role]}</TableCell>
                      <TableCell>{party.name}</TableCell>
                      <TableCell>{[party.phone, party.email].filter(Boolean).join(' · ') || '—'}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Stack>
        </Section>

        <Section title="Policy">
          <Stack spacing={2}>
            <Facts
              items={[
                ['Policy number', policy.policyNumber],
                ['Status', <Chip key="status" label={policy.status} color={policy.status === 'Active' ? 'success' : 'warning'} variant="outlined" />],
                ['Period', `${formatDate(policy.effectiveFrom)} – ${formatDate(policy.effectiveTo)}`],
                ['Sum insured', formatMoney(policy.sumInsured)],
                ['Policy excess', formatMoney(policy.excess)],
              ]}
            />
            {policy.coverages.length > 0 && (
              <Table size="small" aria-label="Coverages">
                <TableHead>
                  <TableRow>
                    <TableCell>Coverage</TableCell>
                    <TableCell align="right">Limit</TableCell>
                    <TableCell align="right">Excess</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {policy.coverages.map((coverage) => (
                    <TableRow key={coverage.name}>
                      <TableCell>{coverage.name}</TableCell>
                      <TableCell align="right">{formatMoney(coverage.limit)}</TableCell>
                      <TableCell align="right">{formatMoney(coverage.excess)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Stack>
        </Section>
      </Stack>

      <Section title="Notes">
        <NotesPanel claimId={claim.id} focusRequest={noteFocusRequest} />
      </Section>
    </Box>
  )
}
