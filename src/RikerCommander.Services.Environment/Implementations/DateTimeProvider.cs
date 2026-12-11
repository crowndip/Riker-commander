using System;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.Environment.Implementations;

public class DateTimeProvider : IDateTimeProvider
{
    public DateTime Now => DateTime.Now;
}