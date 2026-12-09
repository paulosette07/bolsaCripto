'use client';

import { AlertCircle, Loader2, Minus, Plus, RotateCcw, Ruler, X } from 'lucide-react';
import { useCallback, useEffect, useId, useMemo, useRef, useState } from 'react';

import {
  formatPercent,
  formatPrice,
  formatPriceAxis,
  formatShortDate,
  formatShortTime
} from '@/lib/format';
import type {
  AssetRef,
  Currency,
  HistoryPoint,
  MarketRange,
  PriceHistory
} from '@/lib/market/types';
import { MARKET_RANGES, RANGE_LABELS } from '@/lib/market/types';

interface PriceChartProps {
  asset: AssetRef;
  initialRange: MarketRange;
  initialPoints: HistoryPoint[];
  /** Fallback de cor quando há menos de 2 pontos no histórico. */
  changePercent: number | null;
  /** Moeda dos preços já carregados e das próximas requisições. */
  currency?: Currency;
  height?: number;
}

type ChartStyle = 'area' | 'line';

interface WindowBounds {
  start: number;
  end: number;
}

interface SummaryStats {
  open: number;
  close: number;
  high: number;
  low: number;
  highIndex: number;
  lowIndex: number;
  changeValue: number;
  changePercent: number;
  isPositive: boolean;
}

const LEFT_MARGIN = 10;
const TOP_MARGIN = 16;
const BOTTOM_MARGIN = 28;
const RIGHT_MARGIN = 86;
const MIN_VISIBLE_POINTS = 6;

const COLORS = {
  up: '#10B981',
  down: '#EF4444',
  ma: '#F59E0B',
  plotBg: '#0E0E11',
  plotBorder: '#232329',
  grid: '#1F1F26',
  vGrid: '#19191F',
  refLine: '#3F3F46',
  crosshair: '#71717A',
  axisText: '#71717A',
  ink: '#F4F4F5',
  inkMuted: '#A1A1AA',
  pillBg: '#26262B',
  pillBorder: '#3F3F46',
  tooltipBg: 'rgba(18, 18, 20, 0.94)',
  hole: '#121214',
  darkPillText: '#04140E'
} as const;

function buildQuery(asset: AssetRef, range: MarketRange, currency: Currency): string {
  const params = new URLSearchParams({
    ticker: asset.ticker,
    type: asset.assetType,
    range,
    currency
  });

  if (asset.cryptoId) {
    params.set('cryptoId', asset.cryptoId);
  }

  return params.toString();
}

function clamp(value: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, value));
}

function resolveMaPeriod(count: number): number {
  if (count >= 40) return 20;
  if (count >= 16) return 7;
  if (count >= 6) return 5;
  return 3;
}

function computeMovingAverage(points: readonly HistoryPoint[], period: number): (number | null)[] {
  const result: (number | null)[] = new Array(points.length).fill(null);

  if (points.length < period || period < 2) {
    return result;
  }

  let sum = 0;

  for (let i = 0; i < points.length; i += 1) {
    const current = points[i];

    if (!current) {
      continue;
    }

    sum += current.price;

    if (i >= period) {
      const leaving = points[i - period];

      if (leaving) {
        sum -= leaving.price;
      }
    }

    if (i >= period - 1) {
      result[i] = sum / period;
    }
  }

  return result;
}

function computeSummary(
  points: readonly HistoryPoint[],
  startIndex: number,
  endIndex: number
): SummaryStats | null {
  if (points.length === 0) {
    return null;
  }

  const start = clamp(startIndex, 0, points.length - 1);
  const end = clamp(endIndex, start, points.length - 1);

  const startPoint = points[start];
  const endPoint = points[end];

  if (!startPoint || !endPoint) {
    return null;
  }

  const open = startPoint.price;
  const close = endPoint.price;
  let high = open;
  let low = open;
  let highIndex = start;
  let lowIndex = start;

  for (let i = start + 1; i <= end; i += 1) {
    const pt = points[i];

    if (!pt) {
      continue;
    }

    const price = pt.price;

    if (price > high) {
      high = price;
      highIndex = i;
    }

    if (price < low) {
      low = price;
      lowIndex = i;
    }
  }

  const changeValue = close - open;
  const changePercent = open > 0 ? (changeValue / open) * 100 : 0;

  return {
    open,
    close,
    high,
    low,
    highIndex,
    lowIndex,
    changeValue,
    changePercent,
    isPositive: changeValue >= 0
  };
}

function computeYBounds(
  minPrice: number,
  maxPrice: number,
  logarithmic: boolean
): { min: number; max: number } {
  if (logarithmic && minPrice > 0 && maxPrice > 0) {
    const logMin = Math.log10(minPrice);
    const logMax = Math.log10(maxPrice);

    if (Math.abs(logMax - logMin) < 1e-6) {
      return { min: Math.pow(10, logMin - 0.03), max: Math.pow(10, logMax + 0.03) };
    }

    const pad = (logMax - logMin) * 0.1;

    return { min: Math.pow(10, logMin - pad), max: Math.pow(10, logMax + pad) };
  }

  if (Math.abs(maxPrice - minPrice) < 1e-9) {
    const pad = minPrice === 0 ? 1 : Math.abs(minPrice) * 0.05;

    return { min: minPrice - pad, max: maxPrice + pad };
  }

  const slack = (maxPrice - minPrice) * 0.1;
  const lower = minPrice > 0 && minPrice - slack < 0 ? 0 : minPrice - slack;

  return { min: lower, max: maxPrice + slack };
}

function computeNiceTicks(min: number, max: number, targetCount: number, logarithmic: boolean): number[] {
  if (targetCount < 2 || max <= min || !Number.isFinite(min) || !Number.isFinite(max)) {
    return [];
  }

  if (logarithmic && min > 0 && max > 0) {
    const logMin = Math.log10(min);
    const logMax = Math.log10(max);
    const ticks: number[] = [];

    for (let i = 0; i < targetCount; i += 1) {
      const t = i / (targetCount - 1);
      const raw = Math.pow(10, logMin + (logMax - logMin) * t);
      const mag = Math.pow(10, Math.floor(Math.log10(raw)) - 1);
      const rounded = Math.round(raw / mag) * mag;

      const prevTick = ticks[ticks.length - 1];

      if (rounded >= min && rounded <= max && (prevTick === undefined || rounded > prevTick * 1.001)) {
        ticks.push(rounded);
      }
    }

    return ticks;
  }

  const span = max - min;
  const roughStep = span / Math.max(1, targetCount - 1);
  const magnitude = Math.pow(10, Math.floor(Math.log10(roughStep)));
  const residual = roughStep / magnitude;
  const niceFactor =
    residual <= 1.2 ? 1 : residual <= 2.2 ? 2 : residual <= 3.5 ? 2.5 : residual <= 7 ? 5 : 10;
  const step = niceFactor * magnitude;
  const first = Math.ceil(min / step) * step;
  const ticks: number[] = [];

  for (let v = first; v <= max + step * 1e-6 && ticks.length < 20; v += step) {
    ticks.push(Math.abs(v) < step * 1e-9 ? 0 : v);
  }

  return ticks;
}

function zoomWindow(
  totalCount: number,
  current: WindowBounds,
  anchorRatio: number,
  factor: number
): WindowBounds {
  if (totalCount <= 1) {
    return { start: 0, end: Math.max(0, totalCount - 1) };
  }

  const minSpan = Math.min(totalCount, MIN_VISIBLE_POINTS);
  const start = clamp(current.start, 0, totalCount - 1);
  const end = clamp(current.end, start, totalCount - 1);
  const currentSpan = Math.max(1, end - start + 1);
  const anchor = clamp(anchorRatio, 0, 1);
  const anchorIndex = start + (end - start) * anchor;

  let targetSpan = Math.round(currentSpan * factor);

  if (targetSpan === currentSpan) {
    targetSpan = factor < 1 ? currentSpan - 1 : currentSpan + 1;
  }

  targetSpan = clamp(targetSpan, minSpan, totalCount);

  let newStart = Math.round(anchorIndex - (targetSpan - 1) * anchor);
  let newEnd = newStart + targetSpan - 1;

  if (newStart < 0) {
    newStart = 0;
    newEnd = targetSpan - 1;
  } else if (newEnd > totalCount - 1) {
    newEnd = totalCount - 1;
    newStart = newEnd - targetSpan + 1;
  }

  return { start: newStart, end: newEnd };
}

function panWindow(totalCount: number, origin: WindowBounds, deltaPoints: number): WindowBounds {
  if (totalCount <= 1) {
    return { start: 0, end: Math.max(0, totalCount - 1) };
  }

  const width = origin.end - origin.start;
  const nextStart = clamp(origin.start + deltaPoints, 0, totalCount - 1 - width);

  return { start: nextStart, end: nextStart + width };
}

function formatSignedPrice(value: number, currency: Currency): string {
  const formatted = formatPrice(Math.abs(value), currency);

  return value >= 0 ? `+${formatted}` : `-${formatted}`;
}

function formatDuration(ms: number): string {
  const minutes = ms / 60_000;

  if (minutes < 60) {
    return `${Math.max(1, Math.round(minutes))} min`;
  }

  const hours = minutes / 60;

  if (hours < 24) {
    const h = Math.floor(hours);
    const m = Math.round((hours - h) * 60);

    return m > 0 ? `${h}h ${m}min` : `${h}h`;
  }

  const days = hours / 24;

  if (days < 60) {
    const d = Math.round(days);

    return d === 1 ? '1 dia' : `${d} dias`;
  }

  if (days < 365) {
    const months = Math.max(1, Math.round(days / 30.4375));

    return months === 1 ? '1 mês' : `${months} meses`;
  }

  const years = days / 365.25;

  return `${years.toFixed(1).replace('.', ',')} ${years < 1.5 ? 'ano' : 'anos'}`;
}

function formatAxisTimestamp(timestamp: number, visibleSpanMs: number): string {
  const hours = visibleSpanMs / 3_600_000;

  if (hours <= 36) {
    return formatShortTime(timestamp);
  }

  if (hours <= 24 * 10) {
    return `${formatShortDate(timestamp)} ${formatShortTime(timestamp)}`;
  }

  if (hours <= 24 * 380) {
    return formatShortDate(timestamp);
  }

  return new Intl.DateTimeFormat('pt-BR', {
    month: 'short',
    year: '2-digit',
    timeZone: 'America/Sao_Paulo'
  }).format(new Date(timestamp));
}

function formatCrosshairTimestamp(timestamp: number, includeTime: boolean): string {
  const date = new Intl.DateTimeFormat('pt-BR', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    timeZone: 'America/Sao_Paulo'
  }).format(new Date(timestamp));

  return includeTime ? `${date} · ${formatShortTime(timestamp)}` : date;
}

export function PriceChart({
  asset,
  initialRange,
  initialPoints,
  changePercent,
  currency = 'BRL',
  height = 340
}: PriceChartProps) {
  const [range, setRange] = useState<MarketRange>(initialRange);
  const [points, setPoints] = useState<HistoryPoint[]>(initialPoints);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [chartStyle, setChartStyle] = useState<ChartStyle>('area');
  const [showMa, setShowMa] = useState(false);
  const [useLog, setUseLog] = useState(false);
  const [measureMode, setMeasureMode] = useState(false);
  const [windowBounds, setWindowBounds] = useState<WindowBounds>(() => ({
    start: 0,
    end: Math.max(0, initialPoints.length - 1)
  }));
  const [hoverIndex, setHoverIndex] = useState<number | null>(null);
  const [measureRange, setMeasureRange] = useState<{ start: number; end: number } | null>(null);
  const [containerWidth, setContainerWidth] = useState(720);

  const containerRef = useRef<HTMLDivElement | null>(null);
  const dragStateRef = useRef<
    | { kind: 'none' }
    | { kind: 'pan'; startX: number; origin: WindowBounds }
    | { kind: 'measure'; startX: number; startIndex: number }
  >({ kind: 'none' });

  const gradientId = useId().replace(/:/g, '');
  const clipId = useId().replace(/:/g, '');

  const resetViewportFor = useCallback((nextPoints: readonly HistoryPoint[]) => {
    setWindowBounds({ start: 0, end: Math.max(0, nextPoints.length - 1) });
    setHoverIndex(null);
    setMeasureRange(null);
  }, []);

  const loadRange = useCallback(
    async (nextRange: MarketRange) => {
      setRange(nextRange);

      if (nextRange === initialRange) {
        setPoints(initialPoints);
        resetViewportFor(initialPoints);
        setError(null);
        return;
      }

      setIsLoading(true);
      setError(null);

      try {
        const response = await fetch(`/api/history?${buildQuery(asset, nextRange, currency)}`, {
          headers: { accept: 'application/json' }
        });

        if (!response.ok) {
          const body = (await response.json().catch(() => ({}))) as { error?: string };
          throw new Error(body.error ?? 'Não foi possível carregar o histórico.');
        }

        const history = (await response.json()) as PriceHistory;
        setPoints(history.points);
        resetViewportFor(history.points);
      } catch (loadError) {
        setError(
          loadError instanceof Error ? loadError.message : 'Erro ao carregar o histórico.'
        );
      } finally {
        setIsLoading(false);
      }
    },
    [asset, currency, initialPoints, initialRange, resetViewportFor]
  );

  // Mede a largura do contêiner sem causar setState síncrono em efeito.
  useEffect(() => {
    const node = containerRef.current;

    if (!node || typeof ResizeObserver === 'undefined') {
      return;
    }

    const observer = new ResizeObserver((entries) => {
      const width = entries[0]?.contentRect.width;

      if (typeof width === 'number' && width > 40) {
        setContainerWidth(Math.floor(width));
      }
    });

    observer.observe(node);

    return () => observer.disconnect();
  }, []);

  const safeWindow = useMemo<WindowBounds>(() => {
    if (points.length === 0) {
      return { start: 0, end: 0 };
    }

    const start = clamp(windowBounds.start, 0, points.length - 1);
    const end = clamp(windowBounds.end, start, points.length - 1);

    return { start, end };
  }, [points.length, windowBounds]);

  const plot = useMemo(
    () => ({
      left: LEFT_MARGIN,
      top: TOP_MARGIN,
      width: Math.max(40, containerWidth - LEFT_MARGIN - RIGHT_MARGIN),
      height: Math.max(80, height - TOP_MARGIN - BOTTOM_MARGIN),
      right: Math.max(LEFT_MARGIN + 40, containerWidth - RIGHT_MARGIN),
      bottom: Math.max(TOP_MARGIN + 80, height - BOTTOM_MARGIN)
    }),
    [containerWidth, height]
  );

  const maPeriod = useMemo(() => resolveMaPeriod(points.length), [points.length]);
  const movingAverage = useMemo(
    () => computeMovingAverage(points, maPeriod),
    [points, maPeriod]
  );

  const summary = useMemo(
    () => computeSummary(points, safeWindow.start, safeWindow.end),
    [points, safeWindow]
  );

  const isZoomed =
    points.length > 1 && (safeWindow.start > 0 || safeWindow.end < points.length - 1);
  const visibleCount = points.length === 0 ? 0 : safeWindow.end - safeWindow.start + 1;
  const zoomRatio = points.length > 1 && visibleCount > 0 ? points.length / visibleCount : 1;

  // Zoom com roda do mouse ancorado no cursor (listener não-passivo evita rolar a página).
  useEffect(() => {
    const node = containerRef.current;

    if (!node) {
      return;
    }

    const onWheel = (event: WheelEvent) => {
      if (points.length <= 2) {
        return;
      }

      event.preventDefault();
      const rect = node.getBoundingClientRect();
      const x = event.clientX - rect.left;
      const anchor = clamp((x - plot.left) / plot.width, 0, 1);
      const factor = event.deltaY < 0 ? 0.8 : 1.25;

      setWindowBounds((current) => zoomWindow(points.length, current, anchor, factor));
    };

    node.addEventListener('wheel', onWheel, { passive: false });

    return () => node.removeEventListener('wheel', onWheel);
  }, [points.length, plot.left, plot.width]);

  const { minY, maxY, effectiveLog } = useMemo(() => {
    if (!summary) {
      return { minY: 0, maxY: 1, effectiveLog: false };
    }

    let minP = summary.low;
    let maxP = summary.high;

    if (showMa) {
      for (let i = safeWindow.start; i <= safeWindow.end; i += 1) {
        const val = movingAverage[i];

        if (val !== null && val !== undefined) {
          if (val < minP) minP = val;
          if (val > maxP) maxP = val;
        }
      }
    }

    const canLog = useLog && minP > 0 && maxP > 0;
    const bounds = computeYBounds(minP, maxP, canLog);

    return { minY: bounds.min, maxY: bounds.max, effectiveLog: canLog };
  }, [summary, showMa, safeWindow, movingAverage, useLog]);

  const indexToX = useCallback(
    (index: number) => {
      const span = safeWindow.end - safeWindow.start;

      if (span <= 0) {
        return plot.left + plot.width / 2;
      }

      return plot.left + ((index - safeWindow.start) / span) * plot.width;
    },
    [safeWindow, plot.left, plot.width]
  );

  const mapXToIndex = useCallback(
    (x: number) => {
      if (points.length <= 1 || safeWindow.end <= safeWindow.start) {
        return safeWindow.start;
      }

      const ratio = clamp((x - plot.left) / plot.width, 0, 1);

      return clamp(
        safeWindow.start + Math.round(ratio * (safeWindow.end - safeWindow.start)),
        safeWindow.start,
        safeWindow.end
      );
    },
    [points.length, safeWindow, plot.left, plot.width]
  );

  const priceToY = useCallback(
    (price: number) => {
      let ratio: number;

      if (effectiveLog) {
        const clamped = Math.max(price, minY);
        const lMin = Math.log10(minY);
        const lMax = Math.log10(maxY);
        ratio = Math.abs(lMax - lMin) < 1e-9 ? 0.5 : (Math.log10(clamped) - lMin) / (lMax - lMin);
      } else {
        ratio = Math.abs(maxY - minY) < 1e-9 ? 0.5 : (price - minY) / (maxY - minY);
      }

      return plot.bottom - clamp(ratio, 0, 1) * plot.height;
    },
    [effectiveLog, minY, maxY, plot.bottom, plot.height]
  );

  const visibleSpanMs = useMemo(() => {
    const first = points[safeWindow.start];
    const last = points[safeWindow.end];

    if (!first || !last || safeWindow.end <= safeWindow.start) {
      return 0;
    }

    return Math.max(0, last.timestamp - first.timestamp);
  }, [points, safeWindow]);

  const includeTime = useMemo(() => {
    if (points.length < 2 || safeWindow.end <= safeWindow.start) {
      return range === '1d' || range === '5d';
    }

    const avgStepMs = visibleSpanMs / Math.max(1, safeWindow.end - safeWindow.start);

    return avgStepMs < 18 * 3_600_000;
  }, [points.length, safeWindow, visibleSpanMs, range]);

  const isUp = summary ? summary.isPositive : (changePercent ?? 0) >= 0;
  const strokeColor = isUp ? COLORS.up : COLORS.down;

  const yTicks = useMemo(
    () => computeNiceTicks(minY, maxY, 6, effectiveLog),
    [minY, maxY, effectiveLog]
  );

  const xTicks = useMemo(() => {
    if (points.length === 0) {
      return [] as { index: number; x: number; label: string }[];
    }

    const count = safeWindow.end - safeWindow.start + 1;
    const maxLabels = clamp(Math.floor(plot.width / 110), 3, 8);
    const step = Math.max(1, Math.ceil(Math.max(1, count - 1) / Math.max(1, maxLabels - 1)));
    const result: { index: number; x: number; label: string }[] = [];

    for (let idx = safeWindow.start; idx <= safeWindow.end; idx += step) {
      const pt = points[idx];

      if (!pt) {
        continue;
      }

      result.push({
        index: idx,
        x: indexToX(idx),
        label: formatAxisTimestamp(pt.timestamp, visibleSpanMs)
      });
    }

    const lastPt = points[safeWindow.end];

    if (count > 1 && lastPt && result[result.length - 1]?.index !== safeWindow.end) {
      const lastX = indexToX(safeWindow.end);
      const prevX = result[result.length - 1]?.x ?? -Infinity;

      if (lastX - prevX > 65) {
        result.push({
          index: safeWindow.end,
          x: lastX,
          label: formatAxisTimestamp(lastPt.timestamp, visibleSpanMs)
        });
      }
    }

    return result;
  }, [points, safeWindow, plot.width, indexToX, visibleSpanMs]);

  const { linePath, areaPath, maPath } = useMemo(() => {
    if (points.length === 0) {
      return { linePath: '', areaPath: '', maPath: '' };
    }

    const segments: string[] = [];
    let firstX = 0;
    let lastX = 0;

    for (let i = safeWindow.start; i <= safeWindow.end; i += 1) {
      const pt = points[i];

      if (!pt) {
        continue;
      }

      const x = indexToX(i);
      const y = priceToY(pt.price);

      if (segments.length === 0) {
        firstX = x;
        segments.push(`M ${x.toFixed(2)} ${y.toFixed(2)}`);
      } else {
        segments.push(`L ${x.toFixed(2)} ${y.toFixed(2)}`);
      }

      lastX = x;
    }

    const line = segments.join(' ');
    const area =
      segments.length > 1
        ? `${line} L ${lastX.toFixed(2)} ${plot.bottom.toFixed(2)} L ${firstX.toFixed(2)} ${plot.bottom.toFixed(2)} Z`
        : '';

    const maSegments: string[] = [];
    let maStarted = false;

    if (showMa) {
      for (let i = safeWindow.start; i <= safeWindow.end; i += 1) {
        const val = movingAverage[i];

        if (val === null || val === undefined) {
          continue;
        }

        const x = indexToX(i);
        const y = priceToY(val);
        maSegments.push(`${maStarted ? 'L' : 'M'} ${x.toFixed(2)} ${y.toFixed(2)}`);
        maStarted = true;
      }
    }

    return { linePath: line, areaPath: area, maPath: maSegments.join(' ') };
  }, [points, safeWindow, indexToX, priceToY, plot.bottom, showMa, movingAverage]);

  const activeHoverIndex =
    hoverIndex !== null && points.length > 0
      ? clamp(hoverIndex, safeWindow.start, safeWindow.end)
      : null;
  const hoverPoint = activeHoverIndex !== null ? points[activeHoverIndex] : null;
  const hoverMa =
    activeHoverIndex !== null && showMa ? movingAverage[activeHoverIndex] ?? null : null;

  const measurement = useMemo(() => {
    if (!measureRange || points.length === 0 || measureRange.start === measureRange.end) {
      return null;
    }

    const fromIndex = clamp(Math.min(measureRange.start, measureRange.end), 0, points.length - 1);
    const toIndex = clamp(Math.max(measureRange.start, measureRange.end), 0, points.length - 1);

    if (fromIndex === toIndex) {
      return null;
    }

    const from = points[fromIndex];
    const to = points[toIndex];

    if (!from || !to) {
      return null;
    }

    const deltaValue = to.price - from.price;
    const deltaPercent = from.price > 0 ? (deltaValue / from.price) * 100 : 0;

    return {
      fromIndex,
      toIndex,
      from,
      to,
      deltaValue,
      deltaPercent,
      durationMs: Math.max(0, to.timestamp - from.timestamp),
      isPositive: deltaValue >= 0
    };
  }, [measureRange, points]);

  const handlePointerDown = (event: React.PointerEvent<SVGSVGElement>) => {
    if (points.length < 2) {
      return;
    }

    const rect = event.currentTarget.getBoundingClientRect();
    const x = event.clientX - rect.left;
    const y = event.clientY - rect.top;

    if (x < plot.left || x > plot.right || y < plot.top || y > plot.bottom) {
      return;
    }

    event.currentTarget.setPointerCapture(event.pointerId);

    const shouldMeasure = measureMode || event.shiftKey || !isZoomed;

    if (shouldMeasure) {
      const startIndex = mapXToIndex(x);
      dragStateRef.current = { kind: 'measure', startX: x, startIndex };
      setMeasureRange({ start: startIndex, end: startIndex });
    } else {
      dragStateRef.current = { kind: 'pan', startX: x, origin: safeWindow };
    }
  };

  const handlePointerMove = (event: React.PointerEvent<SVGSVGElement>) => {
    if (points.length === 0) {
      return;
    }

    const rect = event.currentTarget.getBoundingClientRect();
    const x = event.clientX - rect.left;
    const y = event.clientY - rect.top;
    const drag = dragStateRef.current;

    if (drag.kind === 'pan') {
      const span = Math.max(1, drag.origin.end - drag.origin.start);
      const pixelsPerPoint = plot.width / span;
      const deltaPoints = Math.round((drag.startX - x) / Math.max(0.5, pixelsPerPoint));
      setWindowBounds(panWindow(points.length, drag.origin, deltaPoints));
      return;
    }

    if (drag.kind === 'measure') {
      const endIndex = mapXToIndex(x);
      setMeasureRange({ start: drag.startIndex, end: endIndex });
      setHoverIndex(endIndex);
      return;
    }

    if (x >= plot.left - 8 && x <= plot.right + 8 && y >= plot.top - 8 && y <= plot.bottom + 8) {
      setHoverIndex(mapXToIndex(x));
    } else {
      setHoverIndex(null);
    }
  };

  const handlePointerUp = (event: React.PointerEvent<SVGSVGElement>) => {
    const drag = dragStateRef.current;

    if (drag.kind === 'none') {
      return;
    }

    if (event.currentTarget.hasPointerCapture(event.pointerId)) {
      event.currentTarget.releasePointerCapture(event.pointerId);
    }

    if (drag.kind === 'measure') {
      const rect = event.currentTarget.getBoundingClientRect();
      const x = event.clientX - rect.left;

      if (Math.abs(x - drag.startX) < 8) {
        setMeasureRange(null);
      }
    }

    dragStateRef.current = { kind: 'none' };
  };

  const handleDoubleClick = () => {
    setMeasureRange(null);
    setWindowBounds({ start: 0, end: Math.max(0, points.length - 1) });
  };

  if (error) {
    return (
      <div className="surface-card flex flex-col items-center justify-center gap-2 p-8 text-center">
        <AlertCircle className="size-5 text-down" aria-hidden="true" />
        <p className="text-sm text-ink-muted">{error}</p>
        <button
          type="button"
          onClick={() => void loadRange(range)}
          className="text-xs font-medium text-up underline-offset-4 hover:underline"
        >
          Tentar novamente
        </button>
      </div>
    );
  }

  // Cabeçalho dinâmico: mostra ponto sob o cursor ou resumo do período visível
  const readoutPrice = hoverPoint ? hoverPoint.price : summary?.close ?? null;
  const readoutDeltaValue =
    hoverPoint && summary ? hoverPoint.price - summary.open : summary?.changeValue ?? null;
  const readoutDeltaPercent =
    hoverPoint && summary && summary.open > 0
      ? ((hoverPoint.price - summary.open) / summary.open) * 100
      : summary?.changePercent ?? null;
  const readoutIsUp = (readoutDeltaValue ?? 0) >= 0;

  return (
    <div>
      {/* Linha 1: seletor de período + ferramentas de análise e zoom */}
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          <div className="flex rounded-[8px] border border-line bg-canvas p-0.5">
            {MARKET_RANGES.map((marketRange) => (
              <button
                key={marketRange}
                type="button"
                onClick={() => void loadRange(marketRange)}
                aria-pressed={range === marketRange}
                className={`rounded-[6px] px-2.5 py-1 text-xs font-medium transition-colors ${
                  range === marketRange
                    ? 'bg-surface-3 text-ink'
                    : 'text-ink-faint hover:text-ink-muted'
                }`}
              >
                {RANGE_LABELS[marketRange]}
              </button>
            ))}
          </div>

          {isLoading ? (
            <Loader2 className="size-3.5 animate-spin text-ink-faint" aria-label="Carregando" />
          ) : null}
        </div>

        <div className="flex flex-wrap items-center gap-1.5">
          <div className="flex rounded-[8px] border border-line bg-canvas p-0.5">
            <button
              type="button"
              onClick={() => setChartStyle('area')}
              aria-pressed={chartStyle === 'area'}
              className={`rounded-[6px] px-2 py-0.5 text-[11px] font-medium transition-colors ${
                chartStyle === 'area'
                  ? 'bg-surface-3 text-ink'
                  : 'text-ink-faint hover:text-ink-muted'
              }`}
            >
              Área
            </button>
            <button
              type="button"
              onClick={() => setChartStyle('line')}
              aria-pressed={chartStyle === 'line'}
              className={`rounded-[6px] px-2 py-0.5 text-[11px] font-medium transition-colors ${
                chartStyle === 'line'
                  ? 'bg-surface-3 text-ink'
                  : 'text-ink-faint hover:text-ink-muted'
              }`}
            >
              Linha
            </button>
          </div>

          <button
            type="button"
            onClick={() => setShowMa((prev) => !prev)}
            aria-pressed={showMa}
            title="Média móvel simples (SMA)"
            className={`rounded-[6px] border px-2 py-1 text-[11px] font-medium transition-colors ${
              showMa
                ? 'border-warn/70 bg-warn/15 text-warn'
                : 'border-line text-ink-faint hover:border-line-strong hover:text-ink-muted'
            }`}
          >
            MM {maPeriod}
          </button>

          <button
            type="button"
            onClick={() => setUseLog((prev) => !prev)}
            aria-pressed={useLog}
            title="Escala vertical logarítmica"
            className={`rounded-[6px] border px-2 py-1 text-[11px] font-medium transition-colors ${
              useLog
                ? 'border-up/70 bg-surface-3 text-up'
                : 'border-line text-ink-faint hover:border-line-strong hover:text-ink-muted'
            }`}
          >
            Log
          </button>

          <button
            type="button"
            onClick={() => setMeasureMode((prev) => !prev)}
            aria-pressed={measureMode}
            title="Medir variação entre dois pontos"
            className={`inline-flex items-center gap-1 rounded-[6px] border px-2 py-1 text-[11px] font-medium transition-colors ${
              measureMode
                ? 'border-up/70 bg-surface-3 text-up'
                : 'border-line text-ink-faint hover:border-line-strong hover:text-ink-muted'
            }`}
          >
            <Ruler className="size-3" aria-hidden="true" />
            Medir
          </button>

          <button
            type="button"
            onClick={() => setWindowBounds((cur) => zoomWindow(points.length, cur, 0.5, 1.38))}
            aria-label="Afastar zoom"
            title="Afastar zoom"
            className="rounded-[6px] border border-line p-1 text-ink-faint transition-colors hover:border-line-strong hover:text-ink"
          >
            <Minus className="size-3.5" aria-hidden="true" />
          </button>

          <button
            type="button"
            onClick={() => setWindowBounds((cur) => zoomWindow(points.length, cur, 0.5, 0.72))}
            aria-label="Aproximar zoom"
            title="Aproximar zoom"
            className="rounded-[6px] border border-line p-1 text-ink-faint transition-colors hover:border-line-strong hover:text-ink"
          >
            <Plus className="size-3.5" aria-hidden="true" />
          </button>

          {isZoomed ? (
            <button
              type="button"
              onClick={() => setWindowBounds({ start: 0, end: Math.max(0, points.length - 1) })}
              className="inline-flex items-center gap-1 rounded-[6px] border border-up/50 bg-surface-3 px-2 py-1 text-[11px] font-medium text-up transition-colors hover:border-up"
            >
              <RotateCcw className="size-3" aria-hidden="true" />
              {zoomRatio.toFixed(1).replace('.', ',')}x · Resetar
            </button>
          ) : null}

          {measurement ? (
            <button
              type="button"
              onClick={() => setMeasureRange(null)}
              className="inline-flex items-center gap-1 rounded-[6px] border border-line px-2 py-1 text-[11px] font-medium text-ink-muted transition-colors hover:border-line-strong hover:text-ink"
            >
              <X className="size-3" aria-hidden="true" />
              Limpar
            </button>
          ) : null}
        </div>
      </div>

      {/* Linha 2: barra de leitura ao vivo (ponto sob o cursor ou resumo do período) */}
      {summary ? (
        <div className="mb-3 flex flex-wrap items-center justify-between gap-x-4 gap-y-1.5 rounded-[8px] border border-line bg-canvas/70 px-3 py-2 text-xs">
          <div className="flex flex-wrap items-center gap-2.5">
            {readoutPrice !== null ? (
              <span className="numeric font-semibold text-ink">
                {formatPrice(readoutPrice, currency)}
              </span>
            ) : null}

            {readoutDeltaPercent !== null && readoutDeltaValue !== null ? (
              <span
                className={`numeric rounded-[5px] px-1.5 py-0.5 text-[11px] font-semibold ${
                  readoutIsUp ? 'bg-up/15 text-up' : 'bg-down/15 text-down'
                }`}
              >
                {formatPercent(readoutDeltaPercent)} · {formatSignedPrice(readoutDeltaValue, currency)}
              </span>
            ) : null}

            <span className="numeric text-[11px] text-ink-faint">
              {hoverPoint
                ? formatCrosshairTimestamp(hoverPoint.timestamp, includeTime)
                : `No período (${RANGE_LABELS[range]})`}
            </span>

            {hoverMa !== null ? (
              <span className="numeric text-[11px] text-warn">
                MM {maPeriod}: {formatPrice(hoverMa, currency)}
              </span>
            ) : null}
          </div>

          <div className="flex flex-wrap items-center gap-3 text-[11px]">
            <span className="text-ink-faint">
              Abert. <span className="numeric text-ink">{formatPrice(summary.open, currency)}</span>
            </span>
            <span className="text-ink-faint">
              Máx. <span className="numeric text-up">{formatPrice(summary.high, currency)}</span>
            </span>
            <span className="text-ink-faint">
              Mín. <span className="numeric text-down">{formatPrice(summary.low, currency)}</span>
            </span>
          </div>
        </div>
      ) : null}

      {points.length === 0 ? (
        <div
          className="flex items-center justify-center rounded-[12px] border border-line bg-surface text-sm text-ink-muted"
          style={{ height }}
        >
          Sem histórico disponível para este período.
        </div>
      ) : (
        <div ref={containerRef} className="w-full select-none" style={{ height }}>
          <svg
            width={containerWidth}
            height={height}
            role="img"
            aria-label={`Gráfico interativo de preços de ${asset.ticker}`}
            onPointerDown={handlePointerDown}
            onPointerMove={handlePointerMove}
            onPointerUp={handlePointerUp}
            onPointerLeave={() => {
              if (dragStateRef.current.kind === 'none') {
                setHoverIndex(null);
              }
            }}
            onDoubleClick={handleDoubleClick}
            className={isZoomed && !measureMode ? 'cursor-grab active:cursor-grabbing' : 'cursor-crosshair'}
          >
            <defs>
              <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor={strokeColor} stopOpacity={0.3} />
                <stop offset="70%" stopColor={strokeColor} stopOpacity={0.07} />
                <stop offset="100%" stopColor={strokeColor} stopOpacity={0} />
              </linearGradient>
              <clipPath id={clipId}>
                <rect x={plot.left} y={plot.top} width={plot.width} height={plot.height} rx={8} />
              </clipPath>
            </defs>

            {/* Fundo do plot */}
            <rect
              x={plot.left}
              y={plot.top}
              width={plot.width}
              height={plot.height}
              rx={8}
              fill={COLORS.plotBg}
              stroke={COLORS.plotBorder}
              strokeWidth={1}
            />

            {/* Grade horizontal + eixo Y à direita */}
            {yTicks.map((tick) => {
              const y = Math.floor(priceToY(tick)) + 0.5;

              if (y < plot.top + 8 || y > plot.bottom - 8) {
                return null;
              }

              return (
                <g key={tick}>
                  <line
                    x1={plot.left + 1}
                    y1={y}
                    x2={plot.right - 1}
                    y2={y}
                    stroke={COLORS.grid}
                    strokeWidth={1}
                  />
                  <text
                    x={plot.right + 8}
                    y={y + 3.5}
                    fill={COLORS.axisText}
                    fontSize={10.5}
                    fontFamily="var(--font-mono)"
                  >
                    {formatPriceAxis(tick)}
                  </text>
                </g>
              );
            })}

            {/* Grade vertical sutil + eixo X adaptativo */}
            {xTicks.map((tick) => {
              const sx = Math.floor(tick.x) + 0.5;
              const anchor =
                tick.x - plot.left < 36
                  ? 'start'
                  : plot.right - tick.x < 36
                    ? 'end'
                    : 'middle';

              return (
                <g key={tick.index}>
                  {tick.index > safeWindow.start && tick.index < safeWindow.end ? (
                    <line
                      x1={sx}
                      y1={plot.top + 1}
                      x2={sx}
                      y2={plot.bottom - 1}
                      stroke={COLORS.vGrid}
                      strokeWidth={1}
                    />
                  ) : null}
                  <text
                    x={clamp(tick.x, plot.left + 2, plot.right - 2)}
                    y={plot.bottom + 17}
                    textAnchor={anchor}
                    fill={COLORS.axisText}
                    fontSize={10}
                    fontFamily="var(--font-mono)"
                  >
                    {tick.label}
                  </text>
                </g>
              );
            })}

            {/* Linha pontilhada de referência na abertura do período */}
            {summary ? (
              <line
                x1={plot.left + 1}
                y1={Math.floor(priceToY(summary.open)) + 0.5}
                x2={plot.right - 1}
                y2={Math.floor(priceToY(summary.open)) + 0.5}
                stroke={COLORS.refLine}
                strokeDasharray="3 4"
                strokeWidth={1}
              />
            ) : null}

            {/* Séries e overlays dentro do recorte do plot */}
            <g clipPath={`url(#${clipId})`}>
              {chartStyle === 'area' && areaPath ? (
                <path d={areaPath} fill={`url(#${gradientId})`} />
              ) : null}

              {linePath ? (
                <path
                  d={linePath}
                  fill="none"
                  stroke={strokeColor}
                  strokeWidth={2}
                  strokeLinejoin="round"
                  strokeLinecap="round"
                />
              ) : null}

              {showMa && maPath ? (
                <path
                  d={maPath}
                  fill="none"
                  stroke={COLORS.ma}
                  strokeWidth={1.4}
                  strokeOpacity={0.88}
                  strokeLinejoin="round"
                />
              ) : null}

              {/* Marcadores de máxima e mínima visíveis */}
              {summary && summary.high !== summary.low && visibleCount >= 4 ? (() => {
                const highX = indexToX(summary.highIndex);
                const highY = priceToY(summary.high);
                const lowX = indexToX(summary.lowIndex);
                const lowY = priceToY(summary.low);
                const highLabel = `Máx ${formatPriceAxis(summary.high)}`;
                const lowLabel = `Mín ${formatPriceAxis(summary.low)}`;
                const highBoxW = highLabel.length * 6.2 + 12;
                const lowBoxW = lowLabel.length * 6.2 + 12;
                const highBoxX = clamp(highX - highBoxW / 2, plot.left + 4, plot.right - highBoxW - 4);
                const highBoxY = Math.max(plot.top + 4, highY - 24);
                const lowBoxX = clamp(lowX - lowBoxW / 2, plot.left + 4, plot.right - lowBoxW - 4);
                const lowBoxY = Math.min(plot.bottom - 22, lowY + 7);

                return (
                  <g pointerEvents="none">
                    <circle cx={highX} cy={highY} r={3.2} fill={COLORS.up} stroke={COLORS.hole} strokeWidth={1.8} />
                    <rect x={highBoxX} y={highBoxY} width={highBoxW} height={17} rx={4} fill={COLORS.tooltipBg} stroke={COLORS.plotBorder} />
                    <text x={highBoxX + 6} y={highBoxY + 12} fill={COLORS.inkMuted} fontSize={9.5} fontFamily="var(--font-mono)">
                      {highLabel}
                    </text>

                    <circle cx={lowX} cy={lowY} r={3.2} fill={COLORS.down} stroke={COLORS.hole} strokeWidth={1.8} />
                    <rect x={lowBoxX} y={lowBoxY} width={lowBoxW} height={17} rx={4} fill={COLORS.tooltipBg} stroke={COLORS.plotBorder} />
                    <text x={lowBoxX + 6} y={lowBoxY + 12} fill={COLORS.inkMuted} fontSize={9.5} fontFamily="var(--font-mono)">
                      {lowLabel}
                    </text>
                  </g>
                );
              })() : null}

              {/* Faixa e cartão de medição entre dois pontos */}
              {measurement ? (() => {
                const x1 = clamp(indexToX(measurement.fromIndex), plot.left, plot.right);
                const x2 = clamp(indexToX(measurement.toIndex), plot.left, plot.right);
                const y1 = priceToY(measurement.from.price);
                const y2 = priceToY(measurement.to.price);
                const tone = measurement.isPositive ? COLORS.up : COLORS.down;
                const line1 = `${formatPercent(measurement.deltaPercent)} (${formatSignedPrice(measurement.deltaValue, currency)})`;
                const line2 = `${formatPrice(measurement.from.price, currency)} → ${formatPrice(measurement.to.price, currency)}`;
                const line3 = `${formatAxisTimestamp(measurement.from.timestamp, visibleSpanMs)} → ${formatAxisTimestamp(measurement.to.timestamp, visibleSpanMs)} · ${formatDuration(measurement.durationMs)}`;
                const cardW = Math.max(line1.length, line2.length, line3.length) * 6.5 + 22;
                const cardH = 60;
                const cardX = clamp((x1 + x2) / 2 - cardW / 2, plot.left + 8, plot.right - cardW - 8);
                const cardY = plot.top + 10;

                return (
                  <g pointerEvents="none">
                    <rect
                      x={Math.min(x1, x2)}
                      y={plot.top}
                      width={Math.max(1, Math.abs(x2 - x1))}
                      height={plot.height}
                      fill={tone}
                      fillOpacity={0.14}
                    />
                    <line x1={x1} y1={plot.top} x2={x1} y2={plot.bottom} stroke={tone} strokeOpacity={0.75} strokeWidth={1.2} />
                    <line x1={x2} y1={plot.top} x2={x2} y2={plot.bottom} stroke={tone} strokeOpacity={0.75} strokeWidth={1.2} />
                    <line x1={x1} y1={y1} x2={x2} y2={y2} stroke={tone} strokeDasharray="4 3" strokeWidth={1.3} />
                    <circle cx={x1} cy={y1} r={4} fill={tone} stroke={COLORS.hole} strokeWidth={2} />
                    <circle cx={x2} cy={y2} r={4} fill={tone} stroke={COLORS.hole} strokeWidth={2} />
                    <rect x={cardX} y={cardY} width={cardW} height={cardH} rx={8} fill={COLORS.tooltipBg} stroke={tone} strokeOpacity={0.75} />
                    <text x={cardX + 10} y={cardY + 18} fill={tone} fontSize={11.5} fontWeight={600} fontFamily="var(--font-mono)">
                      {line1}
                    </text>
                    <text x={cardX + 10} y={cardY + 35} fill={COLORS.ink} fontSize={10.5} fontFamily="var(--font-mono)">
                      {line2}
                    </text>
                    <text x={cardX + 10} y={cardY + 51} fill={COLORS.inkMuted} fontSize={10}>
                      {line3}
                    </text>
                  </g>
                );
              })() : null}
            </g>

            {/* Linha tracejada + pílula do preço mais recente no eixo Y (estilo TradingView) */}
            {summary ? (() => {
              const latestY = Math.floor(priceToY(summary.close)) + 0.5;
              const pillY = clamp(latestY - 10, plot.top, plot.bottom - 20);

              return (
                <g pointerEvents="none">
                  <line
                    x1={plot.left + 1}
                    y1={latestY}
                    x2={plot.right}
                    y2={latestY}
                    stroke={strokeColor}
                    strokeOpacity={0.55}
                    strokeDasharray="3 3"
                    strokeWidth={1}
                  />
                  <rect
                    x={plot.right + 4}
                    y={pillY}
                    width={RIGHT_MARGIN - 8}
                    height={20}
                    rx={4}
                    fill={strokeColor}
                  />
                  <text
                    x={plot.right + 10}
                    y={pillY + 13.5}
                    fill={isUp ? COLORS.darkPillText : '#FFFFFF'}
                    fontSize={10.5}
                    fontWeight={600}
                    fontFamily="var(--font-mono)"
                  >
                    {formatPriceAxis(summary.close)}
                  </text>
                </g>
              );
            })() : null}

            {/* Crosshair interativo + pílulas nos eixos + cartão HUD flutuante */}
            {hoverPoint && activeHoverIndex !== null && summary ? (() => {
              const x = indexToX(activeHoverIndex);
              const y = priceToY(hoverPoint.price);
              const sx = Math.floor(x) + 0.5;
              const sy = Math.floor(y) + 0.5;
              const yPillY = clamp(y - 10, plot.top, plot.bottom - 20);
              const tsText = formatCrosshairTimestamp(hoverPoint.timestamp, includeTime);
              const xPillW = Math.max(82, tsText.length * 6.2 + 14);
              const xPillX = clamp(x - xPillW / 2, plot.left, plot.right - xPillW);

              const deltaValue = hoverPoint.price - summary.open;
              const deltaPercent = summary.open > 0 ? (deltaValue / summary.open) * 100 : 0;
              const deltaTone = deltaValue >= 0 ? COLORS.up : COLORS.down;

              const priceLabel = formatPrice(hoverPoint.price, currency);
              const deltaLabel = `${formatPercent(deltaPercent)} ${formatSignedPrice(deltaValue, currency)}`;
              const maLabel = hoverMa !== null ? `MM ${maPeriod}  ${formatPrice(hoverMa, currency)}` : null;

              const boxW =
                Math.max(tsText.length, priceLabel.length * 1.15, deltaLabel.length, maLabel?.length ?? 0) * 6.5 + 22;
              const boxH = maLabel ? 78 : 62;
              const boxX =
                x + 14 + boxW <= plot.right - 6
                  ? x + 14
                  : Math.max(plot.left + 6, x - 14 - boxW);
              const boxY = clamp(y - boxH / 2, plot.top + 8, plot.bottom - boxH - 8);

              return (
                <g pointerEvents="none">
                  <line x1={sx} y1={plot.top + 1} x2={sx} y2={plot.bottom - 1} stroke={COLORS.crosshair} strokeDasharray="4 4" strokeWidth={1} />
                  <line x1={plot.left + 1} y1={sy} x2={plot.right - 1} y2={sy} stroke={COLORS.crosshair} strokeDasharray="4 4" strokeWidth={1} />

                  {hoverMa !== null ? (
                    <circle cx={x} cy={priceToY(hoverMa)} r={3.5} fill={COLORS.ma} stroke={COLORS.hole} strokeWidth={1.8} />
                  ) : null}

                  <circle cx={x} cy={y} r={9} fill={strokeColor} fillOpacity={0.24} />
                  <circle cx={x} cy={y} r={4.5} fill={strokeColor} stroke={COLORS.hole} strokeWidth={2} />

                  {/* Pílula Y */}
                  <rect x={plot.right + 4} y={yPillY} width={RIGHT_MARGIN - 8} height={20} rx={4} fill={COLORS.pillBg} stroke={COLORS.pillBorder} />
                  <text x={plot.right + 10} y={yPillY + 13.5} fill={COLORS.ink} fontSize={10.5} fontWeight={600} fontFamily="var(--font-mono)">
                    {formatPriceAxis(hoverPoint.price)}
                  </text>

                  {/* Pílula X */}
                  <rect x={xPillX} y={plot.bottom + 4} width={xPillW} height={20} rx={4} fill={COLORS.pillBg} stroke={COLORS.pillBorder} />
                  <text x={xPillX + xPillW / 2} y={plot.bottom + 17.5} textAnchor="middle" fill={COLORS.ink} fontSize={10} fontFamily="var(--font-mono)">
                    {tsText}
                  </text>

                  {/* Cartão HUD flutuante (oculto quando há medição exibida) */}
                  {!measurement ? (
                    <g>
                      <rect x={boxX} y={boxY} width={boxW} height={boxH} rx={8} fill={COLORS.tooltipBg} stroke={COLORS.pillBorder} />
                      <text x={boxX + 11} y={boxY + 18} fill={COLORS.inkMuted} fontSize={10.5} fontWeight={600}>
                        {tsText}
                      </text>
                      <text x={boxX + 11} y={boxY + 37} fill={COLORS.ink} fontSize={13} fontWeight={600} fontFamily="var(--font-mono)">
                        {priceLabel}
                      </text>
                      <text x={boxX + 11} y={boxY + 53} fill={deltaTone} fontSize={11} fontFamily="var(--font-mono)">
                        {deltaLabel}
                      </text>
                      {maLabel ? (
                        <text x={boxX + 11} y={boxY + 69} fill={COLORS.ma} fontSize={10.5} fontFamily="var(--font-mono)">
                          {maLabel}
                        </text>
                      ) : null}
                    </g>
                  ) : null}
                </g>
              );
            })() : null}
          </svg>
        </div>
      )}

      <p className="mt-2 text-[11px] text-ink-faint">
        Passe o mouse para inspecionar · Role para zoom · Arraste para medir (ou mover ampliado) · Duplo clique reseta
      </p>
    </div>
  );
}
