using System;

namespace RikerCommander.Services.Environment.Interfaces;

public interface IDateTimeProvider
{
    DateTime Now { get; }
}