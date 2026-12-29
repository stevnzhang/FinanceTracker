import { useState } from 'react'
import { useToday } from '../../features/ledger/useLedger'
import { BarChart } from '../BarChart'
import { Button } from '../Button'
import { addMonths, monthLabel, monthName } from '../dates'
import { Drawer } from '../Drawer'
import { Figure } from '../Figure'
import { Money } from '../Money'
import { MonthPicker } from '../MonthPicker'
import { Donut } from '../Donut'
import { MiniRing, Ring } from '../Ring'
import { moneyText } from '../moneyText'
import { ShareBar } from '../ShareBar'
import { SLICES } from '../slices'
import { StatTile } from '../StatTile'
import { UsualBar } from '../UsualBar'
import { Labelled, Section } from './parts'

const AMOUNTS = [237.2, 594.75, 390.4, 462.1, 497.8, 181.9]

export function FiguresSection() {
  const current = useToday().slice(0, 7)
  const [month, setMonth] = useState(current)
  const [open, setOpen] = useState(false)
  const bars = AMOUNTS.map((amount, i) => {
    const day = addMonths(`${current}-01`, i - AMOUNTS.length + 1)
    return { key: day.slice(0, 7), label: monthName(day), amount, name: monthLabel(day), mark: i === AMOUNTS.length - 1 ? 310 : null }
  })

  return (
    <Section id="figures" title="Figures and charts" note="Home's pieces. Any figure that adds up transactions opens them; one worked out from others, such as Left over, opens nothing.">
      <div className="grid gap-5 md:grid-cols-2">
        <Labelled label="MonthPicker · the arrows stay put whatever the month's name; the name opens a year of months" stretch>
          <MonthPicker value={month} min={bars[0].key} max={current} onChange={setMonth} />
        </Labelled>
        <Labelled label="Figure · tints under the pointer when it opens its list, and ends in › on phones; plain otherwise" stretch>
          <div className="flex flex-col">
            <Figure label="Income" onClick={() => setOpen(true)}>
              <Money amount={6000} />
            </Figure>
            <Figure label="Left over">
              <Money amount={4018.1} />
            </Figure>
          </div>
        </Labelled>
        <Labelled label="BarChart · six places; dashed line for the usual month, solid for the usual by today; hover shows a card on desktop" stretch>
          <BarChart bars={bars} selected={month} line={436.45} onPick={setMonth} preview={(key) => <span className="text-body font-semibold">{monthLabel(`${key}-01`)}</span>} />
        </Labelled>
        <Labelled label="StatTile (desktop) with a UsualBar · green up to the usual, marked by a line, orange past it" stretch>
          <StatTile
            label="Shopping"
            amount={120}
            comparison={
              <span className="text-caption font-medium text-warning">
                <Money amount={40} /> over usual
              </span>
            }
            bar={<UsualBar amount={120} usual={80} />}
            note={
              <>
                Usually <Money amount={80} />
              </>
            }
            onClick={() => setOpen(true)}
          />
        </Labelled>
        <Labelled label="StatTile with a limit · the same bar against it, red past it, with what is left or over beside the amount" stretch>
          <StatTile
            label="Restaurants"
            amount={212.5}
            comparison={
              <span className="text-caption font-medium text-danger">
                <Money amount={12.5} /> over <Money amount={200} />
              </span>
            }
            bar={<UsualBar amount={212.5} usual={200} past="bg-danger" />}
            note={
              <>
                Usually <Money amount={180} />
              </>
            }
            onClick={() => setOpen(true)}
          />
        </Labelled>
        <Labelled label="Donut · pointing at or tapping a slice names it in the middle" stretch>
          <Donut slices={SLICES.map((color, i) => ({ key: color.fill, name: `Category ${i + 1}`, amount: 160 - i * 9, color, icon: 'shopping' }))}>
            {(slice) => (
              <>
                <span className="text-caption text-text-muted">{slice?.name ?? 'Total'}</span>
                <span className="text-title font-bold">{moneyText(slice?.amount ?? SLICES.reduce((sum, _, i) => sum + 160 - i * 9, 0))}</span>
              </>
            )}
          </Donut>
        </Labelled>
        <Labelled label="Ring · how much of one amount is spent, around what is left; past it, red with a mark. MiniRing in rows, with an icon on the phone" stretch>
          <div className="flex flex-wrap gap-4">
            <Ring share={0.6}>
              <span className="text-label text-text-muted">Left to spend</span>
              <Money amount={300} className="text-figure font-bold" />
            </Ring>
            <Ring share={0} over>
              <span className="text-label text-text-muted">Over budget</span>
              <Money amount={20} className="text-figure font-bold text-danger" />
            </Ring>
            <span className="flex items-center gap-3">
              <MiniRing share={0.48} />
              <MiniRing share={0} over />
              <MiniRing share={0.48} icon="groceries" />
            </span>
          </div>
        </Labelled>
        <Labelled label="ShareBar" stretch>
          <ShareBar share={0.4} />
        </Labelled>
        <Labelled label="Drawer (desktop) · what a figure adds up, over the page" stretch>
          <Button variant="secondary" onClick={() => setOpen(true)} className="self-start">
            Open a drawer
          </Button>
        </Labelled>
      </div>
      <Drawer open={open} onClose={() => setOpen(false)} title="Rent" subtitle={monthLabel(`${month}-01`)} footer={<span className="text-caption text-text-muted">A link to the whole list goes here</span>}>
        <Money amount={1800} className="text-figure font-bold" />
      </Drawer>
    </Section>
  )
}
