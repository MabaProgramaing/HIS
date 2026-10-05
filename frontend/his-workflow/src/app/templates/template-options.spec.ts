import { parseVariables, placeholdersIn, templateStatusSeverity } from './template-options';

describe('template options', () => {
  it('finds each {{name}} placeholder once, in order, with the engine\'s \\w+ pattern', () => {
    expect(placeholdersIn('Hi {{ employeeName }}', 'Leave {{leaveType}} for {{employeeName}}; {{bad.dotted}}'))
      .toEqual(['employeeName', 'leaveType']);
  });

  it('parses the allowed-variables CSV, ignoring blanks and whitespace', () => {
    expect(parseVariables(' employeeName, ,leaveType ,')).toEqual(['employeeName', 'leaveType']);
    expect(parseVariables('')).toEqual([]);
  });

  it('maps statuses to tag severities', () => {
    expect(templateStatusSeverity('Published')).toBe('success');
    expect(templateStatusSeverity('Draft')).toBe('warn');
    expect(templateStatusSeverity('Deprecated')).toBe('secondary');
  });
});
