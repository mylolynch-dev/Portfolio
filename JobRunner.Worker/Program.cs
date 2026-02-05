using JobRunner.Core.Data;
using JobRunner.Worker;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddDbContext<JobRunnerDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("JobRunnerDb")));

builder.Services.AddHostedService<RunnerService>();

builder.Build().Run();