
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Text;

namespace ForumPlatform.Social.Application.Notifications.GetNotifications
{
	public class GetNotificationsQueryValidator : AbstractValidator<GetNotificationsQuery>
	{
		public GetNotificationsQueryValidator()
		{
			RuleFor(x => x.Limit).InclusiveBetween(1, 100).WithMessage("Limit must be between 1 and 100.");
		}
	}
}
