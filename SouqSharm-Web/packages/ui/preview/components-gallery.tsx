import { ArrowRight, Inbox, MoreHorizontal, ShoppingBag } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardContent,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle,
  Checkbox,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogTrigger,
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
  EmptyState,
  Field,
  Input,
  Label,
  Pagination,
  Select,
  Separator,
  Table,
  TableBody,
  TableCaption,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
  Tabs,
  TabsContent,
  TabsList,
  TabsTrigger,
  Textarea,
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
  type Language,
} from '../src';

/** Development-only: every shared component with SAMPLE texts in ar, en and ru. Not part of any app. */
const TEXT: Record<
  Language,
  {
    title: string;
    stores: string;
    name: string;
    status: string;
    active: string;
    draft: string;
    prev: string;
    next: string;
    page: (page: number, total: number) => string;
    emptyTitle: string;
    emptyBody: string;
    clear: string;
    email: string;
    hint: string;
    error: string;
    notes: string;
    terms: string;
    open: string;
    dialogTitle: string;
    dialogBody: string;
    close: string;
    confirm: string;
    actions: string;
    tabA: string;
    tabB: string;
    here: string;
    colours: string;
  }
> = {
  en: {
    title: 'Shared components',
    stores: 'Stores',
    name: 'Store',
    status: 'Status',
    active: 'Active',
    draft: 'Draft',
    prev: 'Previous',
    next: 'Next',
    page: (page, total) => `Page ${page} of ${total}`,
    emptyTitle: 'No stores match your search',
    emptyBody: 'Clear the filters to see every store.',
    clear: 'Clear filters',
    email: 'Email',
    hint: 'We never share it.',
    error: 'Enter an email like name@example.com.',
    notes: 'Notes',
    terms: 'I accept the terms',
    open: 'Open dialog',
    dialogTitle: 'Close this store?',
    dialogBody: 'Sales stop at once. You can reopen the store later.',
    close: 'Close',
    confirm: 'Close store',
    actions: 'Actions',
    tabA: 'Details',
    tabB: 'History',
    here: 'You are here',
    colours: 'Colour roles',
  },
  ar: {
    title: 'المكونات المشتركة',
    stores: 'المتاجر',
    name: 'المتجر',
    status: 'الحالة',
    active: 'نشط',
    draft: 'مسودة',
    prev: 'السابق',
    next: 'التالي',
    page: (page, total) => `صفحة ${page} من ${total}`,
    emptyTitle: 'لا توجد متاجر مطابقة لبحثك',
    emptyBody: 'امسح الفلاتر لعرض كل المتاجر.',
    clear: 'مسح الفلاتر',
    email: 'البريد الإلكتروني',
    hint: 'لن نشاركه مع أحد.',
    error: 'اكتب بريدًا مثل name@example.com.',
    notes: 'ملاحظات',
    terms: 'أوافق على الشروط',
    open: 'فتح النافذة',
    dialogTitle: 'إغلاق هذا المتجر؟',
    dialogBody: 'تتوقف المبيعات فورًا ويمكنك إعادة فتحه لاحقًا.',
    close: 'إغلاق',
    confirm: 'إغلاق المتجر',
    actions: 'إجراءات',
    tabA: 'التفاصيل',
    tabB: 'السجل',
    here: 'أنت هنا',
    colours: 'أدوار الألوان',
  },
  ru: {
    title: 'Общие компоненты',
    stores: 'Магазины',
    name: 'Магазин',
    status: 'Статус',
    active: 'Активен',
    draft: 'Черновик',
    prev: 'Назад',
    next: 'Далее',
    page: (page, total) => `Страница ${page} из ${total}`,
    emptyTitle: 'Нет магазинов по вашему запросу',
    emptyBody: 'Сбросьте фильтры, чтобы увидеть все магазины.',
    clear: 'Сбросить фильтры',
    email: 'Эл. почта',
    hint: 'Мы никому её не передаём.',
    error: 'Введите адрес вида name@example.com.',
    notes: 'Заметки',
    terms: 'Принимаю условия',
    open: 'Открыть окно',
    dialogTitle: 'Закрыть этот магазин?',
    dialogBody: 'Продажи прекратятся сразу. Магазин можно открыть позже.',
    close: 'Закрыть',
    confirm: 'Закрыть магазин',
    actions: 'Действия',
    tabA: 'Сведения',
    tabB: 'История',
    here: 'Вы здесь',
    colours: 'Роли цветов',
  },
};

export function ComponentsGallery({ language }: { language: Language }) {
  const t = TEXT[language];
  const [page, setPage] = useState(2);
  const [agreed, setAgreed] = useState(false);
  return (
    <TooltipProvider delayDuration={200}>
      <main className="mx-auto flex max-w-5xl flex-col gap-section p-4 md:p-6">
        <Breadcrumb label={t.here} items={[{ label: t.stores, href: '#' }, { label: t.title }]} />
        <h1 className="text-title font-semibold">{t.title}</h1>

        <Card>
          <CardHeader>
            <CardTitle as="h2">{t.colours}</CardTitle>
            <CardDescription>
              primary · accent · highlight · offer · fresh · career · sky · navy
            </CardDescription>
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            <div className="flex flex-wrap gap-2">
              <Button>Primary</Button>
              <Button variant="accent">Accent</Button>
              <Button variant="highlight">Highlight</Button>
              <Button variant="offer">Offer</Button>
              <Button variant="secondary">Secondary</Button>
              <Button variant="danger">Danger</Button>
            </div>
            <div className="flex flex-wrap gap-2">
              <Badge tone="neutral">neutral</Badge>
              <Badge tone="success">success</Badge>
              <Badge tone="warning">warning</Badge>
              <Badge tone="danger">danger</Badge>
              <Badge tone="info">info</Badge>
              <Badge tone="offer">
                <bdi dir="ltr">-20%</bdi>
              </Badge>
              <Badge tone="fresh">New</Badge>
              <Badge tone="career">Career</Badge>
              <Badge tone="sky">Sky</Badge>
              <Badge tone="highlight">Best seller</Badge>
            </div>
            <div className="flex flex-wrap gap-2" aria-hidden="true">
              {[
                'bg-primary',
                'bg-accent',
                'bg-highlight',
                'bg-offer-swatch',
                'bg-fresh-swatch',
                'bg-career-swatch',
                'bg-sky-swatch',
                'bg-navy-deep',
                'bg-navy-mid',
              ].map((swatch) => (
                <span
                  key={swatch}
                  className={`size-10 rounded-md border border-border ${swatch}`}
                />
              ))}
            </div>
            <div className="rounded-lg bg-navy-deep p-4 text-on-navy">
              <Button variant="highlight">
                <ShoppingBag aria-hidden="true" className="size-4" />
                {t.confirm}
                <ArrowRight aria-hidden="true" className="size-4 rtl:rotate-180" />
              </Button>
            </div>
          </CardContent>
        </Card>

        <Tabs defaultValue="a">
          <TabsList aria-label={t.stores}>
            <TabsTrigger value="a">{t.tabA}</TabsTrigger>
            <TabsTrigger value="b">{t.tabB}</TabsTrigger>
          </TabsList>
          <TabsContent value="a">
            <Table>
              <TableCaption className="sr-only">{t.stores}</TableCaption>
              <TableHeader>
                <TableRow>
                  <TableHead>{t.name}</TableHead>
                  <TableHead>{t.status}</TableHead>
                  <TableHead>
                    <span className="sr-only">{t.actions}</span>
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {[
                  { name: 'Blue Beam Diving', label: t.active, tone: 'success' as const },
                  { name: 'Sample store 2', label: t.draft, tone: 'warning' as const },
                ].map(({ name, label, tone }) => (
                  <TableRow key={name}>
                    <TableCell className="font-semibold">{name}</TableCell>
                    <TableCell>
                      <Badge tone={tone}>{label}</Badge>
                    </TableCell>
                    <TableCell>
                      <DropdownMenu>
                        <Tooltip>
                          <TooltipTrigger asChild>
                            <DropdownMenuTrigger asChild>
                              <Button variant="ghost" aria-label={t.actions}>
                                <MoreHorizontal aria-hidden="true" className="size-4" />
                              </Button>
                            </DropdownMenuTrigger>
                          </TooltipTrigger>
                          <TooltipContent>{t.actions}</TooltipContent>
                        </Tooltip>
                        <DropdownMenuContent>
                          <DropdownMenuItem>{t.tabA}</DropdownMenuItem>
                          <DropdownMenuItem>{t.confirm}</DropdownMenuItem>
                        </DropdownMenuContent>
                      </DropdownMenu>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TabsContent>
          <TabsContent value="b">
            <EmptyState
              icon={<Inbox className="size-8" />}
              title={t.emptyTitle}
              description={t.emptyBody}
              action={<Button variant="secondary">{t.clear}</Button>}
            />
          </TabsContent>
        </Tabs>

        <Pagination
          page={page}
          totalPages={5}
          onPageChange={setPage}
          labels={{ navigation: t.stores, previous: t.prev, next: t.next, position: t.page }}
        />

        <Card>
          <CardHeader>
            <CardTitle as="h2">{t.email}</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-4 md:grid-cols-2">
            <Field label={t.email} hint={t.hint} error={t.error}>
              {(control) => <Input {...control} dir="ltr" defaultValue="name@" />}
            </Field>
            <Field label={t.status}>
              {(control) => (
                <Select {...control}>
                  <option>{t.active}</option>
                  <option>{t.draft}</option>
                </Select>
              )}
            </Field>
            <Field label={t.notes} className="md:col-span-2">
              {(control) => <Textarea {...control} />}
            </Field>
            <div className="flex items-center gap-2">
              <Checkbox
                id="terms"
                checked={agreed}
                onCheckedChange={(v) => setAgreed(v === true)}
              />
              <Label htmlFor="terms">{t.terms}</Label>
            </div>
          </CardContent>
          <Separator />
          <CardFooter className="pt-4">
            <Dialog>
              <DialogTrigger asChild>
                <Button variant="secondary">{t.open}</Button>
              </DialogTrigger>
              <DialogContent title={t.dialogTitle} description={t.dialogBody} closeLabel={t.close}>
                <DialogFooter>
                  <Button variant="secondary">{t.close}</Button>
                  <Button variant="danger">{t.confirm}</Button>
                </DialogFooter>
              </DialogContent>
            </Dialog>
          </CardFooter>
        </Card>
      </main>
    </TooltipProvider>
  );
}
