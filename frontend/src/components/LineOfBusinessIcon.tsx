import DirectionsCarOutlined from '@mui/icons-material/DirectionsCarOutlined'
import HomeWorkOutlined from '@mui/icons-material/HomeWorkOutlined'
import Tooltip from '@mui/material/Tooltip'
import type { LineOfBusiness } from '@/api/types'
import { lineOfBusinessLabels } from '@/components/labels'

export function LineOfBusinessIcon({ lineOfBusiness }: { lineOfBusiness: LineOfBusiness }) {
  const Icon = lineOfBusiness === 'Motor' ? DirectionsCarOutlined : HomeWorkOutlined
  const label = lineOfBusinessLabels[lineOfBusiness]
  return (
    <Tooltip title={label}>
      <Icon fontSize="small" color="action" titleAccess={label} />
    </Tooltip>
  )
}
