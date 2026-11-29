# Modules

كل Module (Bounded Context) بيتحط هنا في فولدر باسمه:

```
Modules/<Name>/
├── SouqSharm.<Name>.Domain          ← Aggregates، Value Objects، Events، Errors (SharedKernel بس)
├── SouqSharm.<Name>.Application     ← Use cases، Validators، Interfaces
├── SouqSharm.<Name>.Infrastructure  ← DbContext (+ AddSharedKernelInterceptors)، Repositories، IModule
└── SouqSharm.<Name>.Contracts       ← Integration Events + DTOs عامة (ده الوحيد اللي باقي الموديولز تشوفه)
```

- التسجيل في الـ Host سطر واحد: `builder.AddModule<NameModule>();`
- الدليل الكامل: [SoftwareDesigns/03](../../docs/SoftwareDesigns/03-api-building-blocks.md)
- المرجع الحي: `src/Hosting/SouqSharm.Api/Diagnostics/DiagnosticsModule.cs`
