import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { Badge } from './badge';
import { Breadcrumb } from './breadcrumb';
import { Button } from './button';
import { Card, CardContent, CardHeader, CardTitle } from './card';
import { Checkbox } from './checkbox';
import { Dialog, DialogContent, DialogTrigger } from './dialog';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from './dropdown-menu';
import { EmptyState } from './empty-state';
import { Field } from './field';
import { Input } from './input';
import { Label } from './label';
import { Pagination } from './pagination';
import { Select } from './select';
import {
  Table,
  TableBody,
  TableCaption,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from './table';
import { Tabs, TabsContent, TabsList, TabsTrigger } from './tabs';
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from './tooltip';

const labels = {
  navigation: 'Pages',
  previous: 'Previous',
  next: 'Next',
  position: (page: number, total: number) => `Page ${page} of ${total}`,
};

describe('Card', () => {
  it('puts the title in a heading of the level the page needs', () => {
    render(
      <Card>
        <CardHeader>
          <CardTitle as="h2">Orders</CardTitle>
        </CardHeader>
        <CardContent>Body</CardContent>
      </Card>,
    );
    expect(screen.getByRole('heading', { level: 2, name: 'Orders' })).toBeInTheDocument();
  });
});

describe('Table', () => {
  it('is a real table with a caption and column headers', () => {
    render(
      <Table>
        <TableCaption>Stores</TableCaption>
        <TableHeader>
          <TableRow>
            <TableHead>Name</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          <TableRow>
            <TableCell>Blue Beam</TableCell>
          </TableRow>
        </TableBody>
      </Table>,
    );
    expect(screen.getByRole('table', { name: 'Stores' })).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: 'Name' })).toHaveAttribute('scope', 'col');
    expect(screen.getByRole('cell', { name: 'Blue Beam' })).toBeInTheDocument();
  });
});

describe('Pagination', () => {
  it('shows the position, disables the ends and reports the new page', async () => {
    const onPageChange = vi.fn();
    const { rerender } = render(
      <Pagination page={1} totalPages={3} onPageChange={onPageChange} labels={labels} />,
    );
    const nav = screen.getByRole('navigation', { name: 'Pages' });
    expect(within(nav).getByText('Page 1 of 3')).toBeInTheDocument();
    expect(within(nav).getByRole('button', { name: 'Previous' })).toBeDisabled();
    await userEvent.click(within(nav).getByRole('button', { name: 'Next' }));
    expect(onPageChange).toHaveBeenCalledWith(2);
    rerender(<Pagination page={3} totalPages={3} onPageChange={onPageChange} labels={labels} />);
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled();
  });

  it('treats zero pages as one page, so a single page has both buttons disabled', () => {
    render(<Pagination page={1} totalPages={0} onPageChange={() => undefined} labels={labels} />);
    expect(screen.getByText('Page 1 of 1')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled();
  });
});

describe('Breadcrumb', () => {
  it('links the parents and marks the last item as the current page', () => {
    render(
      <Breadcrumb
        label="You are here"
        items={[{ label: 'Stores', href: '/admin/stores' }, { label: 'Blue Beam' }]}
      />,
    );
    expect(screen.getByRole('link', { name: 'Stores' })).toHaveAttribute('href', '/admin/stores');
    expect(screen.getByText('Blue Beam')).toHaveAttribute('aria-current', 'page');
    expect(screen.queryByRole('link', { name: 'Blue Beam' })).toBeNull();
  });
});

describe('Tabs', () => {
  it('moves between panels with the keyboard', async () => {
    render(
      <Tabs defaultValue="a">
        <TabsList aria-label="Sections">
          <TabsTrigger value="a">First</TabsTrigger>
          <TabsTrigger value="b">Second</TabsTrigger>
        </TabsList>
        <TabsContent value="a">Panel A</TabsContent>
        <TabsContent value="b">Panel B</TabsContent>
      </Tabs>,
    );
    expect(screen.getByText('Panel A')).toBeVisible();
    await userEvent.tab();
    await userEvent.keyboard('{ArrowRight}');
    expect(screen.getByRole('tab', { name: 'Second' })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByText('Panel B')).toBeVisible();
  });
});

describe('Select and Checkbox and Field', () => {
  it('Select reports the chosen option through its label', async () => {
    const onChange = vi.fn<(value: string) => void>();
    render(
      <>
        <Label htmlFor="status">Status</Label>
        <Select id="status" onChange={(event) => onChange(event.target.value)}>
          <option value="Draft">Draft</option>
          <option value="Active">Active</option>
        </Select>
      </>,
    );
    await userEvent.selectOptions(screen.getByLabelText('Status'), 'Active');
    expect(onChange).toHaveBeenCalledWith('Active');
  });

  it('Checkbox is labelled and toggles', async () => {
    function Example() {
      const [checked, setChecked] = useState(false);
      return (
        <>
          <Checkbox
            id="terms"
            checked={checked}
            onCheckedChange={(value) => setChecked(value === true)}
          />
          <Label htmlFor="terms">Accept the terms</Label>
        </>
      );
    }
    render(<Example />);
    const box = screen.getByRole('checkbox', { name: 'Accept the terms' });
    expect(box).toHaveAttribute('aria-checked', 'false');
    await userEvent.click(box);
    expect(box).toHaveAttribute('aria-checked', 'true');
  });

  it('Field links the label, the hint and the error to the control', () => {
    render(
      <Field label="Email" hint="We never share it" error="Enter a valid email">
        {(control) => <Input {...control} />}
      </Field>,
    );
    const input = screen.getByLabelText('Email');
    expect(input).toHaveAttribute('aria-invalid', 'true');
    const described = (input.getAttribute('aria-describedby') ?? '').split(' ');
    expect(described).toHaveLength(2);
    expect(screen.getByText('We never share it')).toHaveAttribute('id', described[0]);
    expect(screen.getByText('Enter a valid email')).toHaveAttribute('id', described[1]);
  });

  it('Field adds no aria-describedby when there is no hint and no error', () => {
    render(<Field label="Name">{(control) => <Input {...control} />}</Field>);
    expect(screen.getByLabelText('Name')).not.toHaveAttribute('aria-describedby');
    expect(screen.getByLabelText('Name')).not.toHaveAttribute('aria-invalid');
  });
});

describe('Dialog', () => {
  it('opens with its title, names the close button and closes on Escape', async () => {
    render(
      <Dialog>
        <DialogTrigger asChild>
          <Button>Open</Button>
        </DialogTrigger>
        <DialogContent title="Close store" description="This stops sales." closeLabel="Close">
          <p>Are you sure?</p>
        </DialogContent>
      </Dialog>,
    );
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    const dialog = screen.getByRole('dialog', { name: 'Close store' });
    expect(dialog).toHaveAccessibleDescription('This stops sales.');
    expect(within(dialog).getByRole('button', { name: 'Close' })).toBeInTheDocument();
    await userEvent.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).toBeNull();
    expect(screen.getByRole('button', { name: 'Open' })).toHaveFocus();
  });
});

describe('DropdownMenu and Tooltip', () => {
  it('opens a menu from the keyboard and runs the chosen item', async () => {
    const onSelect = vi.fn();
    render(
      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button>Actions</Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent>
          <DropdownMenuItem onSelect={onSelect}>Close store</DropdownMenuItem>
        </DropdownMenuContent>
      </DropdownMenu>,
    );
    screen.getByRole('button', { name: 'Actions' }).focus();
    await userEvent.keyboard('{Enter}');
    await userEvent.click(await screen.findByRole('menuitem', { name: 'Close store' }));
    expect(onSelect).toHaveBeenCalledTimes(1);
  });

  it('shows the tooltip text when the trigger gets keyboard focus', async () => {
    render(
      <TooltipProvider delayDuration={0}>
        <Tooltip>
          <TooltipTrigger asChild>
            <Button>Info</Button>
          </TooltipTrigger>
          <TooltipContent>Store number</TooltipContent>
        </Tooltip>
      </TooltipProvider>,
    );
    await userEvent.tab();
    expect((await screen.findAllByText('Store number')).length).toBeGreaterThan(0);
  });
});

describe('EmptyState and the new tones', () => {
  it('shows the title, the explanation and the next action', () => {
    render(
      <EmptyState
        title="No stores match"
        description="Clear the filters to see all stores."
        action={<Button>Clear filters</Button>}
      />,
    );
    expect(screen.getByText('No stores match')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Clear filters' })).toBeInTheDocument();
  });

  it('Badge and Button carry the reference colours through token classes only', () => {
    render(
      <>
        <Badge tone="offer">-20%</Badge>
        <Button variant="highlight">Subscribe</Button>
      </>,
    );
    expect(screen.getByText('-20%').className).toContain('bg-offer-tint');
    expect(screen.getByRole('button', { name: 'Subscribe' }).className).toContain('bg-highlight');
  });
});
